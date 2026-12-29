using System.IO;
using OutOpen.Core.Adapters;
using OutOpen.Core.Catalog;
using OutOpen.Core.Config;
using OutOpen.Core.Detection;
using OutOpen.Core.Diagnostics;
using OutOpen.Core.Hosting;

namespace OutOpen.Core.Tests;

public class SourceLaunchGuardTests
{
    private static SourceAppDefinition ChatApp(params string[] sessionProcessNames) => new(
        "test-chat",
        "测试聊天应用",
        "P0",
        sessionProcessNames,
        [],
        [],
        "",
        true,
        "test",
        false,
        sessionProcessNames);

    [Fact]
    public void Guard_is_active_within_window_after_session_process_launch()
    {
        var now = DateTimeOffset.Now;
        var app = ChatApp("TestChat");
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now.AddSeconds(-10)]);

        Assert.True(guard.IsCatchingUp(app, now));
    }

    [Fact]
    public void Guard_is_inactive_after_window()
    {
        var now = DateTimeOffset.Now;
        var app = ChatApp("TestChat");
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now.AddSeconds(-181)]);

        Assert.False(guard.IsCatchingUp(app, now));
    }

    [Fact]
    public void Later_helper_process_does_not_extend_the_protection_window()
    {
        // 模拟 QQ.exe 主进程（10 分钟前启动）和同名 Electron 渲染子进程（刚按需重建）。
        var now = DateTimeOffset.Now;
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now.AddMinutes(-10), now.AddSeconds(-1)]);

        Assert.False(guard.IsCatchingUp(ChatApp("TestChat"), now));
    }

    [Fact]
    public void Earliest_process_start_still_guards_when_helpers_are_also_present()
    {
        var now = DateTimeOffset.Now;
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now.AddSeconds(-40), now.AddSeconds(-5)]);

        Assert.True(guard.IsCatchingUp(ChatApp("TestChat"), now));
    }

    [Fact]
    public void Disabled_window_never_guards_and_does_not_probe()
    {
        var now = DateTimeOffset.Now;
        var app = ChatApp("TestChat");
        var probed = false;
        var guard = new SourceLaunchGuard(TimeSpan.Zero, (_, _) =>
        {
            probed = true;
            return [now];
        });

        Assert.False(guard.IsCatchingUp(app, now));
        Assert.False(probed);
    }

    [Fact]
    public void Source_without_session_process_names_is_never_guarded()
    {
        var now = DateTimeOffset.Now;
        var app = new SourceAppDefinition("other", "其他来源", "P2", ["Other"], [], [], "", false, "test");
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now]);

        Assert.False(guard.IsCatchingUp(app, now));
    }

    [Fact]
    public void Probe_failure_fails_open()
    {
        var guard = new SourceLaunchGuard(
            TimeSpan.FromMinutes(3),
            (_, _) => throw new InvalidOperationException("process is protected"));

        Assert.False(guard.IsCatchingUp(ChatApp("TestChat"), DateTimeOffset.Now));
    }

    [Fact]
    public void Implausibly_future_process_start_is_ignored()
    {
        var now = DateTimeOffset.Now;
        var guard = new SourceLaunchGuard(TimeSpan.FromMinutes(3), (_, _) => [now.AddMinutes(10)]);

        Assert.False(guard.IsCatchingUp(ChatApp("TestChat"), now));
    }

    [Fact]
    public void Chat_session_markers_exclude_auxiliary_preview_process()
    {
        var wechat = SourceApps.Find("wechat")!;
        var qq = SourceApps.Find("qq")!;

        Assert.Equal(["WeChat", "Weixin"], wechat.SessionProcessNames);
        Assert.DoesNotContain("WeChatAppEx", wechat.SessionProcessNames!);
        Assert.Equal(["QQ", "QQNT"], qq.SessionProcessNames);
    }
}

public class FolderWatchCatchUpTests
{
    private static SourceAppDefinition TestApp(string folder) => new(
        "wechat",
        "测试微信",
        "P0",
        [],
        [folder],
        [],
        "",
        true,
        "test",
        false,
        ["TestChat"]);

    private static FolderWatchAdapter CreateAdapter(string folder, SourceLaunchGuard? guard)
    {
        var validator = new FileValidationService(new FileTypeDetector());
        return new FolderWatchAdapter(TestApp(folder), new SourceSettings { Enabled = true }, validator, 0.2, null, guard);
    }

    [Fact]
    public async Task Folder_arrival_during_login_guard_is_not_emitted_but_later_file_is()
    {
        using var dir = new TempDir();
        long launchTicks = DateTimeOffset.Now.UtcTicks;
        var guard = new SourceLaunchGuard(
            TimeSpan.FromMinutes(3),
            (_, _) => [new DateTimeOffset(Interlocked.Read(ref launchTicks), TimeSpan.Zero)]);
        using var adapter = CreateAdapter(dir.Path, guard);
        var arrived = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        adapter.FileArrived += (_, request) => arrived.TrySetResult(request.FilePath);
        adapter.Start();
        Assert.Equal(AdapterState.Running, adapter.State);

        var history = dir.Write("history.pdf", SampleFiles.Pdf);
        await Task.Delay(1600);
        Assert.False(arrived.Task.IsCompleted);
        Assert.False(arrived.Task.IsCompletedSuccessfully);

        Interlocked.Exchange(ref launchTicks, DateTimeOffset.Now.AddMinutes(-10).UtcTicks);
        var fresh = dir.Write("fresh.pdf", SampleFiles.Pdf);
        var completed = await Task.WhenAny(arrived.Task, Task.Delay(TimeSpan.FromSeconds(8)));
        Assert.Same(arrived.Task, completed);
        Assert.Equal(fresh, await arrived.Task);
        Assert.NotEqual(history, await arrived.Task);
    }

    [Fact]
    public async Task Folder_arrival_opens_immediately_when_guard_is_disabled()
    {
        using var dir = new TempDir();
        var guard = new SourceLaunchGuard(TimeSpan.Zero, (_, _) => [DateTimeOffset.Now]);
        using var adapter = CreateAdapter(dir.Path, guard);
        var arrived = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        adapter.FileArrived += (_, request) => arrived.TrySetResult(request.FilePath);
        adapter.Start();

        var fresh = dir.Write("fresh.pdf", SampleFiles.Pdf);
        var completed = await Task.WhenAny(arrived.Task, Task.Delay(TimeSpan.FromSeconds(8)));

        Assert.Same(arrived.Task, completed);
        Assert.Equal(fresh, await arrived.Task);
    }
}

public class OutOpenHostLoginGuardTests
{
    private static OutOpenHost CreateHost(string dataDirectory, Func<SourceAppDefinition, DateTimeOffset, IReadOnlyList<DateTimeOffset>> probe, FakeLauncher launcher) =>
        new(
            dataDirectory,
            log: new ConsoleAppLog(),
            launcher: launcher,
            resolver: new FakeResolver(),
            launchProbe: probe);

    [Fact]
    public void Reload_with_new_folder_does_not_backfill_existing_files()
    {
        using var data = new TempDir();
        using var newFolder = new TempDir();
        var store = new ConfigStore(data.Path);
        var config = ConfigDefaults.Create();
        config.Settings.InterceptQqPreview = false;
        config.Settings.ScanExistingFilesOnStart = false;
        config.Settings.StabilitySeconds = 0.2;
        config.Settings.LoginCatchUpGuardSeconds = 180;
        config.Sources["wechat"].Enabled = true;
        config.Sources["wechat"].ExtraFolders = [];
        config.Sources["qq"].Enabled = false;
        store.Save(config);
        var oldFile = newFolder.Write("already-there.pdf", SampleFiles.Pdf);
        var launcher = new FakeLauncher();
        var launchAt = DateTimeOffset.Now.AddMinutes(-10);
        using var host = CreateHost(data.Path, (_, _) => [launchAt], launcher);
        host.Start();

        host.Config.Sources["wechat"].ExtraFolders.Add(newFolder.Path);
        host.SaveConfig();
        host.ReloadFromDisk();
        Thread.Sleep(900);

        Assert.DoesNotContain(host.RecentResults, result => result.Request.FilePath == oldFile);
        Assert.DoesNotContain(oldFile, launcher.Calls);
    }

    [Fact]
    public void Qq_preview_is_not_intercepted_while_qq_is_in_login_guard()
    {
        using var data = new TempDir();
        using var files = new TempDir();
        var file = files.Write("report.pdf", SampleFiles.Pdf);
        var store = new ConfigStore(data.Path);
        var config = ConfigDefaults.Create();
        config.Settings.InterceptQqPreview = false;
        config.Settings.LoginCatchUpGuardSeconds = 180;
        config.Sources["qq"].Enabled = true;
        config.Sources["wechat"].Enabled = false;
        store.Save(config);
        long launchTicks = DateTimeOffset.Now.UtcTicks;
        var launcher = new FakeLauncher();
        using var host = CreateHost(
            data.Path,
            (app, _) => app.Id == "qq"
                ? [new DateTimeOffset(Interlocked.Read(ref launchTicks), TimeSpan.Zero)]
                : [],
            launcher);
        host.Start();

        Assert.False(host.ShouldInterceptQqPreview(file));
        Assert.Empty(launcher.Calls);

        Interlocked.Exchange(ref launchTicks, DateTimeOffset.Now.AddMinutes(-10).UtcTicks);
        Assert.True(host.ShouldInterceptQqPreview(file));
    }
}
