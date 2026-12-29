using System.Diagnostics;
using OutOpen.Core.Catalog;

namespace OutOpen.Core.Adapters;

/// <summary>
/// 来源应用启动同步保护：微信/QQ 登录后常会把离线期间的附件补下载到接收目录，
/// 这些文件的时间戳是本次落盘时间，目录监听无法与「刚收到的新文件」区分。
/// 因此在主进程刚启动的一小段时间内跳过自动打开，让客户端先完成登录与历史消息同步。
/// </summary>
public sealed class SourceLaunchGuard
{
    private static readonly TimeSpan FutureClockTolerance = TimeSpan.FromSeconds(2);
    private readonly Func<SourceAppDefinition, DateTimeOffset, IReadOnlyList<DateTimeOffset>> _probe;

    public SourceLaunchGuard(
        TimeSpan window,
        Func<SourceAppDefinition, DateTimeOffset, IReadOnlyList<DateTimeOffset>>? processStartProbe = null)
    {
        Window = window < TimeSpan.Zero ? TimeSpan.Zero : window;
        _probe = processStartProbe ?? ReadProcessStartTimes;
    }

    /// <summary>保护窗口；<see cref="TimeSpan.Zero"/> 表示停用。</summary>
    public TimeSpan Window { get; }

    /// <summary>
    /// 在 <paramref name="now"/> 时刻，来源应用是否正处于启动/登录同步保护窗口内。
    /// 只观察会话主进程的启动时间，不注入进程；探测失败时放行，避免因权限问题影响正常自动打开。
    /// </summary>
    public bool IsCatchingUp(SourceAppDefinition app, DateTimeOffset now)
    {
        if (Window <= TimeSpan.Zero || app.SessionProcessNames is not { Count: > 0 })
        {
            return false;
        }

        IReadOnlyList<DateTimeOffset> starts;
        try
        {
            starts = _probe(app, now);
        }
        catch (Exception)
        {
            return false;
        }

        if (starts.Count == 0)
        {
            return false;
        }

        // QQ / 微信（Electron / Chromium 内核）的渲染、GPU、网络等子进程与主进程同名，
        // 且会在使用过程中按需重建，启动时间晚于主进程。只认最早启动的那个（会话主进程），
        // 否则子进程一重建就会把 180 秒保护窗口重新拉长，把真正的新文件也挡掉。
        var earliest = starts.Min();
        var age = now - earliest;
        return age >= -FutureClockTolerance && age <= Window;
    }

    private static IReadOnlyList<DateTimeOffset> ReadProcessStartTimes(SourceAppDefinition app, DateTimeOffset now)
    {
        var starts = new List<DateTimeOffset>();
        if (app.SessionProcessNames is not { Count: > 0 } names)
        {
            return starts;
        }

        foreach (var name in names)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(name);
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var process in processes)
            {
                try
                {
                    starts.Add(process.StartTime);
                }
                catch (Exception)
                {
                    // 进程刚好退出、权限不足或受保护进程取不到启动时间时忽略该进程。
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        return starts;
    }
}
