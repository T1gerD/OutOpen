using System.IO;
using OutOpen.Core.Adapters;
using OutOpen.Core.Catalog;
using OutOpen.Core.Config;
using OutOpen.Core.Hosting;
using OutOpen.Core.Integration;
using OutOpen.Core.Viewers;

namespace OutOpen.Core.Tests;

public class DownloadFolderAndCatalogTests
{
    [Fact]
    public void Qq_definition_watches_system_downloads_and_resolver_appends_it()
    {
        var qq = SourceApps.All.First(a => a.Id == "qq");
        Assert.True(qq.WatchesSystemDownloads);

        using var downloads = new TempDir();
        var folders = FolderResolver.ResolveFolders(qq, null, downloads.Path);

        Assert.Contains(downloads.Path, folders, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Disabling_watch_downloads_removes_the_system_downloads_folder()
    {
        var qq = SourceApps.All.First(a => a.Id == "qq");
        using var downloads = new TempDir();
        var settings = new SourceSettings { Enabled = true, WatchDownloadsFolder = false };

        var folders = FolderResolver.ResolveFolders(qq, settings, downloads.Path);

        Assert.DoesNotContain(downloads.Path, folders, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Old_config_is_migrated_to_watch_downloads_for_qq()
    {
        var config = ConfigDefaults.Create();
        config.Version = 2;
        config.Sources["qq"].WatchDownloadsFolder = false;
        config.Sources["wechat"].WatchDownloadsFolder = false;

        var changed = ConfigStore.Normalize(config);

        Assert.True(changed);
        Assert.Equal(OutOpenConfig.CurrentVersion, config.Version);
        Assert.True(config.Sources["qq"].WatchDownloadsFolder);
        // 微信没有「系统下载目录」语义，不应被顺带打开。
        Assert.False(config.Sources["wechat"].WatchDownloadsFolder);
    }

    [Fact]
    public void Viewer_primary_recommendations_are_free_and_open_source_first()
    {
        var catalog = ViewerCatalog.CreateDefault();

        Assert.Equal("sumatrapdf", catalog.ForExtension(".pdf")[0].Id);
        Assert.Equal("libreoffice", catalog.ForExtension(".docx")[0].Id);
        Assert.Equal("marktext", catalog.ForExtension(".md")[0].Id);
        Assert.Equal("7zip", catalog.ForExtension(".zip")[0].Id);
        Assert.Equal("imageglass", catalog.ForExtension(".png")[0].Id);
        Assert.DoesNotContain(catalog.Entries, e => e.Id is "adobe-acrobat-reader" or "wps" or "winrar" or "maxink");
        Assert.All(catalog.Entries, e => Assert.False(string.IsNullOrWhiteSpace(e.License)));
    }

    [Fact]
    public void Paid_or_subscription_wording_is_not_used_for_recommendations()
    {
        foreach (var entry in ViewerCatalog.CreateDefault().Entries)
        {
            Assert.DoesNotContain("订阅", entry.Purpose);
            Assert.DoesNotContain("付费", entry.Purpose);
        }
    }

    [Fact]
    public void Old_viewer_catalog_file_is_replaced_by_v2()
    {
        using var directory = new TempDir();
        var store = new ViewerCatalogStore(directory.Path);
        store.Save(new ViewerCatalog
        {
            Version = 1,
            Entries = [new ViewerCatalogEntry { Id = "adobe-acrobat-reader", Name = "Adobe", Extensions = [".pdf"] }]
        });

        var loaded = store.LoadOrCreate();

        Assert.Equal(2, loaded.Version);
        Assert.DoesNotContain(loaded.Entries, e => e.Id == "adobe-acrobat-reader");
        Assert.Contains(loaded.Entries, e => e.Id == "sumatrapdf");
    }

    [Fact]
    public void Explorer_context_menu_command_quotes_paths_and_passes_open_flag()
    {
        var command = ExplorerIntegration.BuildCommand(@"C:\Program Files\OutOpen\OutOpen.exe");

        Assert.Equal("\"C:\\Program Files\\OutOpen\\OutOpen.exe\" --open \"%1\"", command);
        Assert.Equal("用 OutOpen 打开", ExplorerIntegration.MenuLabel);
    }

    [Fact]
    public void Instance_channel_delivers_message_to_running_server()
    {
        var pipe = "OutOpen.Test." + Guid.NewGuid().ToString("N");
        using var server = new InstanceChannel(pipe);
        using var received = new ManualResetEventSlim(false);
        string? message = null;
        server.StartServer(text =>
        {
            message = text;
            received.Set();
        });
        Thread.Sleep(150);

        using var client = new InstanceChannel(pipe);
        var sent = client.TrySend(@"C:\tmp\报告.docx", TimeSpan.FromSeconds(3));

        Assert.True(sent);
        Assert.True(received.Wait(TimeSpan.FromSeconds(3)));
        Assert.Equal(@"C:\tmp\报告.docx", message);
    }

    [Fact]
    public void Instance_channel_returns_false_when_nothing_listens()
    {
        using var client = new InstanceChannel("OutOpen.Test.Missing." + Guid.NewGuid().ToString("N"));
        Assert.False(client.TrySend("x", TimeSpan.FromMilliseconds(250)));
    }

    [Fact]
    public void Scan_recent_returns_zero_when_host_not_running()
    {
        using var directory = new TempDir();
        using var host = new OutOpenHost(directory.Path);
        Assert.Equal(0, host.ScanRecent(10));
    }
}
