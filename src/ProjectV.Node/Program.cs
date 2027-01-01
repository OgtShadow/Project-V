using System.Runtime.InteropServices;
using ProjectV.Contracts;
using ProjectV.ModuleHost;
using ProjectV.Node;

Console.InputEncoding = Console.OutputEncoding = System.Text.Encoding.UTF8;

if (Environment.GetEnvironmentVariable("PROJECTV_TOKEN") is not { Length: > 0 } token)
{
    Console.Error.WriteLine("Brak PROJECTV_TOKEN. Najprościej uruchomić węzeł przez scripts/dev.ps1.");
    return 1;
}

using var stop = new CancellationTokenSource();
void Stop(PosixSignalContext signal)
{
    signal.Cancel = true;
    stop.Cancel();
}

using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);

var core = new Uri(Environment.GetEnvironmentVariable("PROJECTV_CORE_URL") is { Length: > 0 } url ? url : NodeProtocol.DefaultCoreUrl);
await using var modules = await ModuleStartup.LoadAsync(RunsOn.Desktop, Console.Out);
var node = new NodeClient(core, token, modules, Console.Out).RunAsync(stop.Token);
if (!Console.IsInputRedirected)
{
    using var chat = new ConsoleChat(core, token, Console.In, Console.Out);
    await Task.WhenAny(node, chat.RunAsync(stop.Token));
    stop.Cancel();
}

await node;
return 0;
