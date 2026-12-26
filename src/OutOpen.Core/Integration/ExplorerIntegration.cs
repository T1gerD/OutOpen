using System.IO;
using Microsoft.Win32;

namespace OutOpen.Core.Integration;

/// <summary>
/// 在资源管理器里为任意文件添加「用 OutOpen 打开」的右键菜单（仅写当前用户 HKCU，不需要管理员权限）。
/// 用于打开不在任何监听目录里的本地文件（例如自己发出、别人发来的旧文件）。
/// </summary>
public static class ExplorerIntegration
{
    public const string ContextMenuKeyPath = @"Software\Classes\*\shell\OutOpen";
    public const string ApplicationKeyPath = @"Software\Classes\Applications\OutOpen.exe";
    public const string MenuLabel = "用 OutOpen 打开";

    /// <summary>右键菜单 / 打开方式实际执行的命令行。</summary>
    public static string BuildCommand(string hostExePath) => $"\"{Path.GetFullPath(hostExePath)}\" --open \"%1\"";

    public static void Apply(bool enabled, string hostExePath)
    {
        if (enabled)
        {
            Enable(hostExePath);
        }
        else
        {
            Disable();
        }
    }

    public static void Enable(string hostExePath)
    {
        var exe = Path.GetFullPath(hostExePath);
        if (!File.Exists(exe))
        {
            throw new FileNotFoundException("找不到 OutOpen 主程序，无法注册右键菜单。", exe);
        }

        using (var menu = Registry.CurrentUser.CreateSubKey(ContextMenuKeyPath))
        {
            menu.SetValue(null, MenuLabel);
            menu.SetValue("Icon", $"\"{exe}\",0");
            menu.SetValue("MultiSelectModel", "Single");
            using var command = menu.CreateSubKey("command");
            command.SetValue(null, BuildCommand(exe));
        }

        // 让「打开方式」列表里也出现 OutOpen。
        using (var app = Registry.CurrentUser.CreateSubKey(ApplicationKeyPath))
        {
            app.SetValue(null, "OutOpen");
            app.SetValue("FriendlyAppName", "OutOpen");
            app.SetValue("ApplicationName", "OutOpen.exe");
            app.SetValue("DefaultIcon", $"\"{exe}\",0");
            using var command = app.CreateSubKey(@"shell\open\command");
            command.SetValue(null, BuildCommand(exe));
        }
    }

    public static void Disable()
    {
        TryDelete(ContextMenuKeyPath);
        TryDelete(ApplicationKeyPath);
    }

    /// <summary>当前用户是否已经注册了 OutOpen 的右键菜单。</summary>
    public static bool IsRegistered()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ContextMenuKeyPath + @"\command");
            return key?.GetValue(null) is string value && value.Contains("--open", StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void TryDelete(string subKey)
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);
        }
        catch (Exception)
        {
            // 卸载 / 关闭开关时不应因为注册表项被占用而中断。
        }
    }
}
