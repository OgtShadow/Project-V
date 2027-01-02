using ProjectV.Client;
using ProjectV.Desktop;

// The program with the quick bar, notifications and the window. It is a client of the core, like the console.
// The node is a separate process, so a failure here does not stop the modules.
using var single = new Mutex(initiallyOwned: true, @"Local\ProjectV.Desktop", out var first);
if (!first)
    return 0;

if (Environment.GetEnvironmentVariable("PROJECTV_TOKEN") is not { Length: > 0 } token)
    return Problem("Brak PROJECTV_TOKEN. Najprościej uruchomić V przez scripts/dev.ps1.");
var core = new Uri(Environment.GetEnvironmentVariable("PROJECTV_CORE_URL") is { Length: > 0 } url ? url : "http://127.0.0.1:5780");

var failed = false;
var thread = new Thread(() =>
{
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    Application.EnableVisualStyles();
    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

    using var chat = new CoreChat(core, token);
    using var assistant = new Assistant(chat);
    using var app = new DesktopApp(assistant);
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
return failed ? 1 : 0;

static int Problem(string text)
{
    MessageBox.Show(text, "V", MessageBoxButtons.OK, MessageBoxIcon.Error);
    return 1;
}
