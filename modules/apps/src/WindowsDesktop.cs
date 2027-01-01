using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace ProjectV.Modules.Apps;

/// <summary>Only what is in the Start menu can be opened, never a path or a command.</summary>
public sealed class WindowsDesktop : IDesktop
{
    private static readonly TimeSpan ListLimit = TimeSpan.FromSeconds(20);

    private const string ListScript = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        $items = (New-Object -ComObject Shell.Application).NameSpace('shell:AppsFolder').Items()
        ConvertTo-Json -Compress @($items | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; Id = $_.Path; Target = [string]$_.ExtendedProperty('System.Link.TargetParsingPath') }
        })
        """;

    public async Task<IReadOnlyList<InstalledApp>> GetAppsAsync(CancellationToken cancellationToken)
    {
        RequireWindows();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(ListLimit);

        using var process = Process.Start(new ProcessStartInfo("powershell")
        {
            ArgumentList = { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(ListScript)) },
            RedirectStandardInput = true, // keeps PowerShell away from the input of the module, which carries MCP
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true,
        })!;

        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return process.ExitCode == 0
                ? JsonSerializer.Deserialize<InstalledApp[]>(await output) ?? []
                : throw new DesktopException($"Could not read the list of applications: {(await errors).Trim()}");
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            cancellationToken.ThrowIfCancellationRequested();
            throw new DesktopException($"Could not read the list of applications in {ListLimit.TotalSeconds:0} s.");
        }
    }

    public void Launch(InstalledApp app)
    {
        RequireWindows();
        try
        {
            // Explorer starts the program, so it gets the normal settings of the user and not the limited ones of this module.
            using var process = Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { $@"shell:AppsFolder\{app.Id}" } });
        }
        catch (Exception ex)
        {
            throw new DesktopException($"Could not open {app.Name}: {ex.Message}", ex);
        }
    }

    public bool IsOpen(InstalledApp app) => WindowsOf(app).Count > 0;

    public void Show(InstalledApp app)
    {
        const int restore = 9; // SW_RESTORE
        if (WindowsOf(app) is not [var window, ..])
            return;
        if (IsIconic(window))
            ShowWindow(window, restore);
        SetForegroundWindow(window);
    }

    public void RequestClose(InstalledApp app)
    {
        const uint close = 0x0010; // WM_CLOSE
        foreach (var window in WindowsOf(app))
            PostMessage(window, close, 0, 0);
    }

    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows())
            throw new DesktopException("Applications can be used only on Windows.");
    }

    private static List<nint> WindowsOf(InstalledApp app)
    {
        RequireWindows();
        return [.. TopWindows().Where(window => Belongs(app, OwnerOf(window)))];
    }

    private static bool Belongs(InstalledApp app, int processId)
    {
        if (AppIdOf(processId) is { } id)
            return id.Equals(app.Id, StringComparison.OrdinalIgnoreCase);
        if (PathOf(processId) is not { } path)
            return false;

        // Some shortcuts start an updater that starts the program, e.g. Discord. Then only the name is the same.
        return path.Equals(app.Target, StringComparison.OrdinalIgnoreCase)
            || Path.GetFileNameWithoutExtension(path).Equals(app.Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
    }

    private static List<nint> TopWindows()
    {
        var windows = new List<nint>();
        EnumWindows((window, _) =>
        {
            // Cloaked windows are kept by the system in the background and the user does not see them.
            if (IsWindowVisible(window) && GetWindowTextLength(window) > 0
                && (DwmGetWindowAttribute(window, 14, out var cloaked, sizeof(int)) != 0 || cloaked == 0))
                windows.Add(window);
            return true;
        }, 0);
        return windows;
    }

    /// <summary>Process of the window. Store applications are shown inside a window of ApplicationFrameHost.</summary>
    private static int OwnerOf(nint window)
    {
        GetWindowThreadProcessId(window, out var owner);
        if (Path.GetFileName(PathOf(owner)) is not { } file || !file.Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            return owner;

        var inner = owner;
        EnumChildWindows(window, (child, _) =>
        {
            GetWindowThreadProcessId(child, out var process);
            if (process == owner)
                return true;
            inner = process;
            return false;
        }, 0);
        return inner;
    }

    private static string? AppIdOf(int processId) => Read(processId, 130, GetApplicationUserModelId);

    private static string? PathOf(int processId) =>
        Read(processId, 1024, (nint process, ref int length, char[] text) => QueryFullProcessImageName(process, 0, text, ref length) ? 0 : 1);

    private delegate int Reader(nint process, ref int length, char[] text);

    /// <summary>Null when the process has no such value or belongs to an administrator.</summary>
    private static string? Read(int processId, int length, Reader read)
    {
        const uint queryLimitedInformation = 0x1000;
        var process = OpenProcess(queryLimitedInformation, false, processId);
        if (process == 0)
            return null;
        try
        {
            var text = new char[length];
            return read(process, ref length, text) == 0 ? new string(text, 0, length).TrimEnd('\0') : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    private delegate bool WindowCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(WindowCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, WindowCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    private static extern int GetWindowTextLength(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int processId);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint window, uint message, nint wide, nint @long);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool inherit, int processId);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetApplicationUserModelId(nint process, ref int length, [Out] char[] id);
}
