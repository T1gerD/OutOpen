using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OutOpen.Core.Integration;

/// <summary>
/// 识别 QQ 里单击文件后弹出的「腾讯文档」预览窗口（QQEX.exe 的 Chrome_WidgetWin_1 顶层窗口，标题就是文件名）。
/// </summary>
public static class QqPreviewMatcher
{
    private static readonly string[] TitleSuffixes = [" - 腾讯文档", " - QQ", " - QQNT"];

    /// <summary>标题是否像「xxx.docx」这样的可预览文件；是则返回去掉后缀的文件名。</summary>
    public static bool IsPreviewTitle(string? title, out string fileName)
    {
        fileName = string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        var text = title.Trim();
        foreach (var suffix in TitleSuffixes)
        {
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                text = text[..^suffix.Length].TrimEnd();
                break;
            }
        }

        if (text.Length == 0 || text.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return false;
        }

        var extension = Path.GetExtension(text);
        if (extension.Length == 0 || Catalog.SupportedTypes.Find(extension) is null)
        {
            return false;
        }

        fileName = text;
        return true;
    }
}

/// <summary>
/// 轮询顶层窗口：当 QQEX/QQ 弹出腾讯文档预览窗口时，用文件名定位本地文件；
/// 命中 OutOpen 规则（非「不接管」）就关掉预览窗口，并交给 OutOpen 现有规则去打开本地文件。
/// 不做进程注入，纯窗口级外部拦截。
/// </summary>
public sealed class QqPreviewInterceptor : IDisposable
{
    private const uint WmClose = 0x0010;
    private const int MaxTitleLength = 1024;
    private const int MaxClassLength = 256;

    private readonly Func<string, string?> _resolvePath;
    private readonly Func<string, bool> _shouldIntercept;
    private readonly Action<string> _intercept;
    private readonly Action<string> _log;
    private readonly Timer _timer;
    private readonly HashSet<long> _previewSeen = [];
    private readonly HashSet<long> _missLogged = [];
    private readonly Dictionary<uint, bool> _qqProcessCache = [];
    private int _polling;
    private bool _disposed;

    public QqPreviewInterceptor(
        Func<string, string?> resolvePath,
        Func<string, bool> shouldIntercept,
        Action<string> intercept,
        Action<string> log,
        int intervalMs = 500)
    {
        _resolvePath = resolvePath;
        _shouldIntercept = shouldIntercept;
        _intercept = intercept;
        _log = log;
        _timer = new Timer(_ => Poll(), null, 800, Math.Max(200, intervalMs));
    }

    /// <summary>扫描一次当前顶层窗口（公开出来便于测试与「立即检查」按钮复用）。</summary>
    public void Poll()
    {
        if (_disposed)
        {
            return;
        }

        if (Interlocked.Exchange(ref _polling, 1) == 1)
        {
            return;
        }

        try
        {
            EnumWindows((hwnd, _) =>
            {
                if (_disposed)
                {
                    return false;
                }

                Consider(hwnd);
                return true;
            }, IntPtr.Zero);
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }

    private void Consider(IntPtr hwnd)
    {
        try
        {
            if (!IsWindowVisible(hwnd))
            {
                return;
            }

            var classBuilder = new StringBuilder(MaxClassLength);
            GetClassName(hwnd, classBuilder, classBuilder.Capacity);
            if (!string.Equals(classBuilder.ToString(), "Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var titleBuilder = new StringBuilder(MaxTitleLength);
            GetWindowText(hwnd, titleBuilder, titleBuilder.Capacity);
            if (!QqPreviewMatcher.IsPreviewTitle(titleBuilder.ToString(), out var fileName))
            {
                return;
            }

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0 || !IsQqFamilyProcess(pid))
            {
                return;
            }

            var key = hwnd.ToInt64();
            if (_previewSeen.Contains(key))
            {
                return;
            }

            string? path;
            try
            {
                path = _resolvePath(fileName);
            }
            catch (Exception)
            {
                path = null;
            }

            if (path is null)
            {
                if (_missLogged.Add(key))
                {
                    _log($"检测到 QQ 文档预览「{fileName}」，但没在本地找到同名文件，保留 QQ 自带预览");
                }

                return;
            }

            bool intercept;
            try
            {
                intercept = _shouldIntercept(path);
            }
            catch (Exception)
            {
                intercept = false;
            }

            if (!intercept)
            {
                _previewSeen.Add(key);
                return;
            }

            _previewSeen.Add(key);
            PostMessage(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
            _log($"已拦截 QQ 腾讯文档预览「{fileName}」，本地文件：{path}");
            try
            {
                _intercept(path);
            }
            catch (Exception)
            {
            }
        }
        catch (Exception)
        {
        }
    }

    private bool IsQqFamilyProcess(uint pid)
    {
        if (_qqProcessCache.TryGetValue(pid, out var cached))
        {
            return cached;
        }

        bool result = false;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            var name = process.ProcessName;
            if (name.Equals("QQEX", StringComparison.OrdinalIgnoreCase)
                || name.Equals("QQ", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var image = process.MainModule?.FileName ?? string.Empty;
                    result = image.Contains("QQNT", StringComparison.OrdinalIgnoreCase)
                             || name.Equals("QQEX", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    result = true;
                }
            }
        }
        catch (Exception)
        {
        }

        if (_qqProcessCache.Count > 512)
        {
            _qqProcessCache.Clear();
        }

        _qqProcessCache[pid] = result;
        return result;
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
