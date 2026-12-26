using System.Diagnostics;
using System.IO;

namespace OutOpen.Core.Integration;

/// <summary>
/// QQ 预览窗口只给文件名（标题），这里用文件名在监听目录、系统下载、桌面、文档、用户目录里找最新的那份本地文件。
/// </summary>
public static class PreviewPathResolver
{
    public static string? Find(string fileName, IEnumerable<string> searchRoots, TimeSpan? budget = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var name = Path.GetFileName(fileName.Trim());
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return null;
        }

        var roots = NormalizeRoots(searchRoots).ToList();
        var limit = budget ?? TimeSpan.FromMilliseconds(1800);

        // 先看各搜索根的直接子文件（最常见：下载文件夹、桌面、文档根目录）。
        foreach (var root in roots)
        {
            try
            {
                var direct = Path.Combine(root, name);
                if (File.Exists(direct))
                {
                    return Path.GetFullPath(direct);
                }
            }
            catch (Exception)
            {
            }
        }

        var stopwatch = Stopwatch.StartNew();
        string? best = null;
        DateTime bestWrite = DateTime.MinValue;
        var pending = new Queue<string>();
        foreach (var root in roots)
        {
            pending.Enqueue(root);
        }

        while (pending.Count > 0 && stopwatch.Elapsed < limit)
        {
            var directory = pending.Dequeue();
            try
            {
                foreach (var file in Directory.EnumerateFiles(directory))
                {
                    if (!string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var write = File.GetLastWriteTimeUtc(file);
                    if (write > bestWrite)
                    {
                        bestWrite = write;
                        best = Path.GetFullPath(file);
                    }
                }

                if (stopwatch.Elapsed >= limit)
                {
                    break;
                }

                foreach (var sub in Directory.EnumerateDirectories(directory))
                {
                    try
                    {
                        // 跳过符号链接 / 联接点，避免循环和反复遍历。
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    pending.Enqueue(sub);
                }
            }
            catch (Exception)
            {
                // 无权限 / 被占用 / 不存在都直接跳过。
            }
        }

        return best;
    }

    private static IEnumerable<string> NormalizeRoots(IEnumerable<string> roots)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            string full;
            try
            {
                full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            }
            catch (Exception)
            {
                continue;
            }

            if (seen.Add(full) && Directory.Exists(full))
            {
                yield return full;
            }
        }
    }
}
