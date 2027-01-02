namespace ProjectV.Modules.Apps;

public interface IDesktop
{
    Task<IReadOnlyList<InstalledApp>> GetAppsAsync(CancellationToken cancellationToken);
    void Launch(InstalledApp app);

    /// <summary>True when the application has a visible window.</summary>
    bool IsOpen(InstalledApp app);

    /// <summary>True also for a program without a window, or one that belongs to an administrator, as some games do.</summary>
    bool IsRunning(InstalledApp app);

    /// <summary>Restores the window and brings it to the front. Windows may only highlight it on the taskbar.</summary>
    void Show(InstalledApp app);

    /// <summary>Asks the windows to close. Never ends a process by force.</summary>
    void RequestClose(InstalledApp app);
}

/// <summary>The message is shown to the model.</summary>
public sealed class DesktopException(string message, Exception? inner = null) : Exception(message, inner);
