namespace ProjectV.Desktop;

/// <summary>How a second start of the program talks to the one that already runs.</summary>
internal static class Signals
{
    public const string ExitArgument = "--exit";

    private const string Running = @"Local\ProjectV.Desktop", Open = Running + ".Open", Exit = Running + ".Exit";

    /// <returns>Null when V already runs.</returns>
    public static Mutex? TakePlace()
    {
        var place = new Mutex(initiallyOwned: true, Running, out var first);
        if (first)
            return place;
        place.Dispose();
        return null;
    }

    public static void AskToOpen() => Ask(Open);

    /// <returns>False when V still runs after the limit.</returns>
    public static bool AskToExit()
    {
        Ask(Exit);
        for (var end = DateTime.UtcNow + TimeSpan.FromSeconds(20); DateTime.UtcNow < end; Thread.Sleep(100))
        {
            if (!Mutex.TryOpenExisting(Running, out var place))
                return true;
            place.Dispose();
        }

        return false;
    }

    public static void Listen(SynchronizationContext ui, Action open, Action exit)
    {
        foreach (var (name, action) in new[] { (Open, open), (Exit, exit) })
        {
            var signal = new EventWaitHandle(false, EventResetMode.AutoReset, name);
            ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => ui.Post(_ => action(), null), null, Timeout.Infinite, executeOnlyOnce: false);
        }
    }

    private static void Ask(string name)
    {
        if (EventWaitHandle.TryOpenExisting(name, out var signal))
        {
            signal.Set();
            signal.Dispose();
        }
    }
}
