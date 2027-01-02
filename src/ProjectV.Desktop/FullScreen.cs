using System.Runtime.InteropServices;

namespace ProjectV.Desktop;

internal static class FullScreen
{
    /// <summary>A game, a film or a presentation takes a whole screen. Windows itself is silent then too.</summary>
    public static bool InUse => SHQueryUserNotificationState(out var state) == 0 && state is (State.Busy or State.Direct3D or State.Presentation);

    private enum State { Busy = 2, Direct3D = 3, Presentation = 4 }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out State state);
}
