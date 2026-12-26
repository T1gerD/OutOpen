using System.IO;
using System.Runtime.InteropServices;

namespace OutOpen.Core.Integration;

/// <summary>
/// 定位当前用户的系统「下载」文件夹。通过 Windows 已知文件夹 API 取得，支持用户把下载目录重定向到其他盘符；
/// 失败时回退到 %USERPROFILE%\Downloads。
/// </summary>
public static class SystemDownloadFolder
{
    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    public static string? GetPath()
    {
        try
        {
            var id = DownloadsFolderId;
            var hr = SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pathPtr);
            if (hr == 0 && pathPtr != IntPtr.Zero)
            {
                try
                {
                    var path = Marshal.PtrToStringUni(pathPtr);
                    if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                    {
                        return Path.GetFullPath(path);
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pathPtr);
                }
            }
        }
        catch (Exception)
        {
            // 回退到约定路径。
        }

        var fallback = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        return Directory.Exists(fallback) ? Path.GetFullPath(fallback) : null;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
