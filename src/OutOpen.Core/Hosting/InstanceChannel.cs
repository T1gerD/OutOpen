using System.IO.Pipes;
using System.Text;

namespace OutOpen.Core.Hosting;

/// <summary>
/// 单实例命令通道：`OutOpen.exe --open "文件"` 在已有实例运行时，把要打开的文件路径通过命名管道交给常驻实例处理，
/// 自己立即退出。管道仅允许当前用户访问。
/// </summary>
public sealed class InstanceChannel : IDisposable
{
    public const string DefaultPipeName = "OutOpen.Commands.v1";

    private readonly string _pipeName;
    private volatile bool _stopping;
    private Thread? _serverThread;

    public InstanceChannel(string? pipeName = null)
    {
        _pipeName = pipeName ?? DefaultPipeName;
    }

    /// <summary>把一条命令（通常是文件绝对路径）发送给正在运行的实例；没有实例时在超时后返回 false。</summary>
    public bool TrySend(string argument, TimeSpan timeout)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            return false;
        }

        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            try
            {
                using var client = new NamedPipeClientStream(
                    ".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                client.Connect((int)Math.Max(1, remaining.TotalMilliseconds));
                using var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
                writer.Write(argument);
                writer.Flush();
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
            catch (IOException)
            {
                // 服务端正在重建管道实例，稍后重试直到超时。
                Thread.Sleep(50);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>在后台线程监听命令；每个连接读到 EOF 后回调一次（在后台线程调用回调）。</summary>
    public void StartServer(Action<string> onMessage)
    {
        if (_serverThread is not null)
        {
            return;
        }

        _stopping = false;
        var thread = new Thread(() =>
        {
            while (!_stopping)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.In,
                        1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                    server.WaitForConnection();
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var text = reader.ReadToEnd().Trim();
                    if (text.Length > 0 && !_stopping)
                    {
                        try
                        {
                            onMessage(text);
                        }
                        catch (Exception)
                        {
                            // 单条命令处理失败不应终止监听循环。
                        }
                    }
                }
                catch (Exception) when (_stopping)
                {
                    break;
                }
                catch (Exception)
                {
                    Thread.Sleep(100);
                }
            }
        })
        {
            IsBackground = true,
            Name = "OutOpen.CommandPipe"
        };

        _serverThread = thread;
        thread.Start();
    }

    public void Dispose()
    {
        _stopping = true;
        try
        {
            // 唤醒阻塞在 WaitForConnection 上的线程。
            using var wake = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            wake.Connect(200);
        }
        catch (Exception)
        {
        }
    }
}
