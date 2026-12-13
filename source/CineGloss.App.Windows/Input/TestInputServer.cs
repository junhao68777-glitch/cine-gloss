using System.IO.Pipes;
using System.Text;
using Microsoft.UI.Dispatching;

namespace CineGloss.App.Windows.Input;

/// <summary>
/// Development-only pipe for keyboard and pointer input (CINEGLOSS_TEST_INPUT=1). Each request line is run on the
/// UI thread and answered with one line, so test scripts drive the app without the real mouse, keyboard focus or
/// foreground window. Line format and replies are those of <see cref="TestInputDriver"/>.
/// </summary>
internal sealed class TestInputServer : IDisposable
{
    /// <summary>One pipe per process, so parallel test runs each drive their own window.</summary>
    public static string PipeName { get; } = $"CineGloss.TestInput.{Environment.ProcessId}";

    private readonly DispatcherQueue queue;
    private readonly Func<string, string> execute;
    private readonly CancellationTokenSource cts = new();

    public TestInputServer(DispatcherQueue queue, Func<string, string> execute)
    {
        this.queue = queue;
        this.execute = execute;
        var token = cts.Token;
        _ = Task.Run(() => RunAsync(token));
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server, utf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                await using var writer = new StreamWriter(server, utf8, leaveOpen: true) { AutoFlush = true };
                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null)
                        break;
                    if (line.Trim().Length == 0)
                        continue;
                    var reply = await RunOnUiAsync(line).ConfigureAwait(false);
                    await writer.WriteLineAsync(reply.AsMemory(), ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (IOException)
            {
                // Client disconnected or pipe error; accept the next connection.
            }
        }
    }

    private Task<string> RunOnUiAsync(string line)
    {
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = queue.TryEnqueue(() =>
        {
            try
            {
                done.SetResult(execute(line));
            }
            catch (Exception ex)
            {
                done.SetResult($"error {ex.GetType().Name}: {ex.Message}");
            }
        });
        if (!queued)
            done.SetResult("error the UI thread is shutting down");
        return done.Task;
    }

    public void Dispose()
    {
        cts.Cancel();
        cts.Dispose();
    }
}
