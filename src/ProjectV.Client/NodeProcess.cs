using System.Diagnostics;
using System.Text;

namespace ProjectV.Client;

/// <summary>Keeps the node running without a window of its own, for V that starts together with Windows.</summary>
/// <param name="log">What the node says, for finding problems. It starts from nothing when it gets too big.</param>
/// <param name="firstDelay">Wait before the second start. It grows when the node ends again and again.</param>
public sealed class NodeProcess(string program, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment, string log, TimeSpan? firstDelay = null)
{
    private const long MaxLog = 1 << 20;
    private static readonly TimeSpan LongestDelay = TimeSpan.FromMinutes(1);

    private readonly TimeSpan _firstDelay = firstDelay ?? TimeSpan.FromSeconds(1);

    /// <summary>Ends after the token is cancelled and the node has stopped its modules.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        var old = new FileInfo(log);
        await using var file = new FileStream(log, old is { Exists: true, Length: < MaxLog } ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        await using var output = TextWriter.Synchronized(new StreamWriter(file, new UTF8Encoding(false)) { AutoFlush = true });

        var delay = _firstDelay;
        while (!cancellationToken.IsCancellationRequested)
        {
            var clock = Stopwatch.StartNew();
            try
            {
                Write($"Węzeł zakończył się z kodem {await RunOnceAsync(Write, cancellationToken)}.");
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Write($"Nie udało się uruchomić węzła: {ex.Message}");
            }

            if (clock.Elapsed > LongestDelay)
                delay = _firstDelay;
            await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            delay = delay * 2 < LongestDelay ? delay * 2 : LongestDelay;
        }

        void Write(string line) => output.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}");
    }

    private async Task<int> RunOnceAsync(Action<string> write, CancellationToken cancellationToken)
    {
        using var node = new Process
        {
            StartInfo = new(program, arguments)
            {
                CreateNoWindow = true,
                // The node stops when its input ends, also when this program is killed, so two nodes never fight for the connection.
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        foreach (var (name, value) in environment)
            node.StartInfo.Environment[name] = value;
        node.OutputDataReceived += (_, e) => { if (e.Data is not null) write(e.Data); };
        node.ErrorDataReceived += (_, e) => { if (e.Data is not null) write(e.Data); };

        node.Start();
        node.BeginOutputReadLine();
        node.BeginErrorReadLine();
        try
        {
            await node.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            node.StandardInput.Close();
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await node.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                node.Kill(); // alone, because programs opened by V for the user are its children
                await node.WaitForExitAsync(CancellationToken.None);
            }
        }

        return node.ExitCode;
    }
}
