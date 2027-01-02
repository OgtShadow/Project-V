using ProjectV.Client;
using ProjectV.Desktop;

// The program with the quick bar, notifications and the window. It is a client of the core, like the console.
// The node is a separate process. Installed V starts it from here, and during work on the code scripts/dev.ps1 does.
if (args.Contains(Signals.ExitArgument))
    return Signals.AskToExit() ? 0 : 1;
using var place = Signals.TakePlace();
if (place is null)
{
    Signals.AskToOpen();
    return 0;
}

if ((Installation.Token ?? Environment.GetEnvironmentVariable("PROJECTV_TOKEN")) is not { Length: > 0 } token)
    return Problem("Brak tokenu. Zainstaluj V jeszcze raz przez scripts/install.ps1 albo uruchom go przez scripts/dev.ps1.");
var core = new Uri(Environment.GetEnvironmentVariable("PROJECTV_CORE_URL") is { Length: > 0 } url ? url : "http://127.0.0.1:5780");

using var stop = new CancellationTokenSource();
var node = Installation.Exists ? Task.Run(() => Installation.CreateNode(core, token).RunAsync(stop.Token)) : Task.CompletedTask;
if (args.Contains(Installation.StartupArgument))
    _ = HelpPrograms.StartMissingAsync();

var failed = false;
var thread = new Thread(() =>
{
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    Application.EnableVisualStyles();
    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

    using var chat = new CoreChat(core, token);
    using var assistant = new Assistant(chat) { CoreStarting = () => HelpPrograms.DockerStarting };
    var backups = new Backups(chat, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectV", "backup.json"), TimeProvider.System);
    using var app = new DesktopApp(assistant, backups);
    app.Failed += ex =>
    {
        failed = true;
        Problem($"Okno V nie działa: {ex.Message}");
        Application.Exit();
    };
    app.Start();
    Application.Run(app);
});
// WebView2 needs a single-threaded apartment, and top-level statements cannot ask for it.
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
stop.Cancel();
await node;
return failed ? 1 : 0;

static int Problem(string text)
{
    MessageBox.Show(text, "V", MessageBoxButtons.OK, MessageBoxIcon.Error);
    return 1;
}
