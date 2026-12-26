using System.IO;
using OutOpen.Core.Adapters;
using OutOpen.Core.Catalog;
using OutOpen.Core.Config;
using OutOpen.Core.Detection;
using OutOpen.Core.Diagnostics;
using OutOpen.Core.Integration;
using OutOpen.Core.Launching;
using OutOpen.Core.Models;
using OutOpen.Core.Pipeline;
using OutOpen.Core.Rules;
using OutOpen.Core.Viewers;

namespace OutOpen.Core.Hosting;

/// <summary>来源应用运行状态，供界面展示。</summary>
public sealed record SourceStatus(
    string Id,
    string DisplayName,
    string Priority,
    bool Enabled,
    AdapterState State,
    IReadOnlyList<string> Folders,
    string? Note);

/// <summary>OutOpen 的组合根：配置、推荐库、适配器、处理链集中在这里，WPF 界面与 CLI 共用。</summary>
public sealed class OutOpenHost : IDisposable
{
    private readonly List<FolderWatchAdapter> _adapters = [];
    private readonly List<InterceptResult> _recentResults = [];
    private readonly object _gate = new();
    private readonly IAppLog _log;
    private readonly IFileLauncher _launcher;
    private readonly IDefaultProgramResolver _resolver;
    private readonly bool _ownsLog;
    private HashSet<string> _lastWatchedFolders = new(StringComparer.OrdinalIgnoreCase);
    private QqPreviewInterceptor? _previewInterceptor;
    private bool _startedOnce;
    private bool _running;
    private bool _disposed;

    public OutOpenHost(
        string? dataDirectory = null,
        IAppLog? log = null,
        IFileLauncher? launcher = null,
        IDefaultProgramResolver? resolver = null,
        ViewerCatalog? catalog = null)
    {
        DataDirectory = dataDirectory ?? DefaultDataDirectory();
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogDirectory);

        _ownsLog = log is null;
        _log = log ?? new FileAppLog(LogDirectory);

        ConfigStore = new ConfigStore(DataDirectory);
        Config = ConfigStore.LoadOrCreate();

        var catalogStore = new ViewerCatalogStore(DataDirectory);
        Catalog = catalog ?? catalogStore.LoadOrCreate();
        if (catalog is null)
        {
            catalogStore.Save(Catalog);
        }

        _launcher = launcher ?? new ShellLauncher();
        _resolver = resolver ?? new WindowsDefaultProgramResolver();

        Detector = new FileTypeDetector();
        Validator = new FileValidationService(Detector);
        Rules = new RulesEngine();
        ViewerAdvisor = new ViewerAdvisor(_resolver, Catalog);
        Pipeline = new InterceptPipeline(
            Detector,
            Validator,
            Rules,
            new DuplicateDetector(Config.Settings.DedupeWindowSeconds),
            _launcher,
            ViewerAdvisor,
            _log);
    }

    public string DataDirectory { get; }

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public ConfigStore ConfigStore { get; }

    public OutOpenConfig Config { get; private set; }

    public ViewerCatalog Catalog { get; }

    public FileTypeDetector Detector { get; }

    public FileValidationService Validator { get; }

    public RulesEngine Rules { get; }

    public ViewerAdvisor ViewerAdvisor { get; }

    public InterceptPipeline Pipeline { get; }

    public IAppLog Log => _log;

    public bool IsRunning => _running;

    /// <summary>最近一次注册资源管理器右键菜单失败的原因；成功时为 null。</summary>
    public string? IntegrationError { get; private set; }

    /// <summary>每次处理完成后触发（可能在后台线程）。</summary>
    public event EventHandler<InterceptResult>? ResultProduced;

    /// <summary>运行状态（启动/暂停/来源状态）发生变化时触发。</summary>
    public event EventHandler? StateChanged;

    public IReadOnlyList<InterceptResult> RecentResults
    {
        get
        {
            lock (_gate)
            {
                return _recentResults.ToList();
            }
        }
    }

    public static string DefaultDataDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "OutOpen");

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(OutOpenHost));
            }

            if (_running)
            {
                return;
            }
        }

        Config = ConfigStore.LoadOrCreate();

        DisposeAdapters();
        var previousFolders = new HashSet<string>(_lastWatchedFolders, StringComparer.OrdinalIgnoreCase);

        foreach (var app in SourceApps.All)
        {
            var settings = Config.Sources.TryGetValue(app.Id, out var stored) ? stored : null;
            if (settings is { Enabled: false })
            {
                continue;
            }

            var adapter = new FolderWatchAdapter(
                app,
                settings,
                Validator,
                Config.Settings.StabilitySeconds,
                _log);

            adapter.FileArrived += OnFileArrived;
            adapter.Start();

            if (Config.Paused)
            {
                adapter.Pause();
            }

            _adapters.Add(adapter);
        }

        _running = true;
        _log.Info($"OutOpen 已启动，监听 {_adapters.Count(a => a.State == AdapterState.Running)} 个来源应用", "host");

        var currentFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var adapter in _adapters)
        {
            foreach (var folder in adapter.WatchedFolders)
            {
                currentFolders.Add(folder);
            }
        }

        var addedFolders = _startedOnce
            ? currentFolders.Where(folder => !previousFolders.Contains(folder)).ToList()
            : [];
        _lastWatchedFolders = currentFolders;
        _startedOnce = true;

        if (Config.Settings.ScanExistingFilesOnStart)
        {
            ScanRecent(10);
        }

        ApplyExplorerIntegration();
        StartQqPreviewInterceptor();
        StateChanged?.Invoke(this, EventArgs.Empty);

        if (addedFolders.Count > 0)
        {
            // 运行期间新增的监听目录（例如刚刚勾选了系统「下载」文件夹）：补扫最近 30 分钟落盘的文件。
            _log.Info($"新增监听目录 {addedFolders.Count} 个，补扫最近 30 分钟的文件", "host");
            Task.Run(() => ScanFolders(addedFolders, 30));
        }
    }

    public void Stop()
    {
        StopQqPreviewInterceptor();
        DisposeAdapters();
        if (_running)
        {
            _log.Info("OutOpen 已停止监听", "host");
        }

        _running = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetPaused(bool paused)
    {
        Config.Paused = paused;
        foreach (var adapter in _adapters)
        {
            if (paused)
            {
                adapter.Pause();
            }
            else
            {
                adapter.Resume();
            }
        }

        ConfigStore.Save(Config);
        _log.Info(paused ? "已暂停接管" : "已恢复接管", "host");
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveConfig()
    {
        ConfigStore.Save(Config);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>解析右键菜单应指向的可执行文件：优先当前桌面宿主，其次同级/上级目录里的 OutOpen.exe。</summary>
    public static string? ResolveIntegrationExecutable()
    {
        var current = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(current)
            && Path.GetFileName(current).Equals("OutOpen.exe", StringComparison.OrdinalIgnoreCase)
            && !current.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase)
            && !current.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase))
        {
            return current;
        }

        var baseDirectory = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDirectory, "OutOpen.exe"),
            Path.GetFullPath(Path.Combine(baseDirectory, "..", "OutOpen.exe"))
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>按当前配置注册/注销资源管理器右键菜单（写 HKCU，可随时关闭）。</summary>
    public void ApplyExplorerIntegration()
    {
        try
        {
            var exe = ResolveIntegrationExecutable();
            if (exe is null)
            {
                IntegrationError = "未找到 OutOpen.exe，右键菜单未注册";
                return;
            }

            ExplorerIntegration.Apply(Config.Settings.ExplorerContextMenu, exe);
            IntegrationError = null;
            _log.Info(Config.Settings.ExplorerContextMenu ? "资源管理器右键菜单已注册" : "资源管理器右键菜单已关闭", "integration");
        }
        catch (Exception ex)
        {
            IntegrationError = ex.Message;
            _log.Warn("注册资源管理器右键菜单失败：" + ex.Message, "integration");
        }
    }

    /// <summary>重新加载配置（界面修改了来源/扩展名后调用）。</summary>
    public void ReloadFromDisk()
    {
        Config = ConfigStore.LoadOrCreate();
        if (_running)
        {
            Stop();
            Start();
        }
        else
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>手动处理一个文件（拖拽、界面按钮、命令行）。</summary>
    public InterceptResult HandleManual(string filePath, OpenTrigger trigger = OpenTrigger.Manual)
    {
        var request = new OpenRequest
        {
            FilePath = filePath,
            SourceAppId = SourceApps.Manual.Id,
            SourceDisplayName = SourceApps.Manual.DisplayName,
            Trigger = trigger,
            DetectedAt = DateTimeOffset.Now
        };

        return Process(request);
    }

    public IReadOnlyList<SourceStatus> GetSources()
    {
        var list = new List<SourceStatus>();

        foreach (var app in SourceApps.All)
        {
            var settings = Config.Sources.TryGetValue(app.Id, out var stored) ? stored : null;
            var adapter = _adapters.FirstOrDefault(a => a.App.Id == app.Id);

            list.Add(new SourceStatus(
                app.Id,
                app.DisplayName,
                app.Priority,
                settings?.Enabled ?? app.EnabledByDefault,
                adapter?.State ?? AdapterState.Stopped,
                adapter?.WatchedFolders ?? FolderResolver.ResolveFolders(app, settings),
                app.Notes));
        }

        return list;
    }

    private void OnFileArrived(object? sender, OpenRequest request) => Process(request);

    /// <summary>启用「QQ 单击文件 → 腾讯文档预览窗口」拦截（受配置开关控制）。</summary>
    private void StartQqPreviewInterceptor()
    {
        StopQqPreviewInterceptor();
        if (!Config.Settings.InterceptQqPreview)
        {
            return;
        }

        var roots = new List<string>();
        foreach (var adapter in _adapters)
        {
            roots.AddRange(adapter.WatchedFolders);
        }

        var downloads = SystemDownloadFolder.GetPath();
        if (!string.IsNullOrWhiteSpace(downloads))
        {
            roots.Add(downloads);
        }

        roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var oneDrive = Environment.GetEnvironmentVariable("OneDrive");
        if (!string.IsNullOrWhiteSpace(oneDrive))
        {
            roots.Add(oneDrive);
        }

        var searchRoots = roots
            .Where(root => !string.IsNullOrWhiteSpace(root))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _previewInterceptor = new QqPreviewInterceptor(
            fileName => PreviewPathResolver.Find(fileName, searchRoots),
            ShouldInterceptQqPreview,
            HandleQqPreviewIntercepted,
            message => _log.Info(message, "qq-preview"));
        _log.Info("已启用 QQ 文档预览拦截：单击文件时关闭腾讯文档预览，按本地规则打开", "qq-preview");
    }

    private void StopQqPreviewInterceptor()
    {
        _previewInterceptor?.Dispose();
        _previewInterceptor = null;
    }

    private bool ShouldInterceptQqPreview(string filePath)
    {
        try
        {
            var request = new OpenRequest
            {
                FilePath = filePath,
                SourceAppId = "qq",
                SourceDisplayName = "QQ",
                Trigger = OpenTrigger.QqPreview
            };
            var decision = Rules.Decide(Config, request, Detector.Detect(filePath));
            return decision.Action != OpenAction.Skip;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void HandleQqPreviewIntercepted(string filePath)
    {
        var request = new OpenRequest
        {
            FilePath = filePath,
            SourceAppId = "qq",
            SourceDisplayName = "QQ",
            Trigger = OpenTrigger.QqPreview,
            DetectedAt = DateTimeOffset.Now
        };
        Process(request);
    }

    private InterceptResult Process(OpenRequest request)
    {
        InterceptResult result;
        try
        {
            result = Pipeline.Handle(request, Config);
        }
        catch (Exception ex)
        {
            _log.Error("处理请求时出现异常：" + ex.Message, "host");
            result = new InterceptResult
            {
                Status = InterceptStatus.Error,
                Request = request,
                CompletedAt = DateTimeOffset.Now,
                Message = ex.Message
            };
        }

        lock (_gate)
        {
            _recentResults.Insert(0, result);
            if (_recentResults.Count > 500)
            {
                _recentResults.RemoveRange(500, _recentResults.Count - 500);
            }
        }

        try
        {
            ResultProduced?.Invoke(this, result);
        }
        catch (Exception ex)
        {
            _log.Warn("结果通知处理器抛出异常：" + ex.Message, "host");
        }

        return result;
    }

    /// <summary>
    /// 扫描所有监听目录中最近 <paramref name="minutes"/> 分钟内修改过的候选文件，并按来源规则重新走一遍处理链。
    /// 用于「打开之前下载的文件」：升级监听目录、或右键/按钮补开时使用。
    /// </summary>
    public int ScanRecent(int minutes = 10)
    {
        if (!_running)
        {
            return 0;
        }

        var folders = _adapters.SelectMany(a => a.WatchedFolders).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return ScanFolders(folders, minutes);
    }

    private int ScanFolders(IReadOnlyCollection<string> folders, int minutes)
    {
        var since = DateTime.Now.AddMinutes(-Math.Max(1, minutes));
        var dispatched = 0;
        var wanted = new HashSet<string>(folders, StringComparer.OrdinalIgnoreCase);

        foreach (var adapter in _adapters)
        {
            foreach (var folder in adapter.WatchedFolders)
            {
                if (!wanted.Contains(folder))
                {
                    continue;
                }

                try
                {
                    foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                    {
                        if (File.GetLastWriteTime(file) < since)
                        {
                            continue;
                        }

                        if (!FolderResolver.IsCandidateFile(file, adapter.App.ExcludedSegments))
                        {
                            continue;
                        }

                        _ = Process(new OpenRequest
                        {
                            FilePath = file,
                            SourceAppId = adapter.App.Id,
                            SourceDisplayName = adapter.App.DisplayName,
                            Trigger = OpenTrigger.StartupScan,
                            DetectedAt = DateTimeOffset.Now
                        });

                        if (++dispatched >= 20)
                        {
                            _log.Info($"扫描最近 {minutes} 分钟：已派发 {dispatched} 个候选文件（达到单次上限）", "host");
                            return dispatched;
                        }
                    }
                }
                catch (Exception)
                {
                    // 单个目录不可读时跳过。
                }
            }
        }

        _log.Info($"扫描最近 {minutes} 分钟：已派发 {dispatched} 个候选文件", "host");
        return dispatched;
    }

    private void DisposeAdapters()
    {
        foreach (var adapter in _adapters)
        {
            try
            {
                adapter.FileArrived -= OnFileArrived;
                adapter.Dispose();
            }
            catch (Exception)
            {
            }
        }

        _adapters.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        if (_ownsLog && _log is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
