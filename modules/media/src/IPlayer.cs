namespace ProjectV.Modules.Media;

public sealed record Track(string Title, string Artist)
{
    public override string ToString() => Artist.Length == 0 ? Title : $"{Title} by {Artist}";
}

/// <param name="Track">Null when nothing is chosen.</param>
public sealed record PlayerState(bool Playing, Track? Track);

/// <summary>The music program of the user. The result of a command is visible in the state after a moment.</summary>
public interface IPlayer
{
    bool IsOpen { get; }

    /// <summary>Null when the program is closed or has not told Windows about itself yet.</summary>
    Task<PlayerState?> ReadAsync();

    /// <returns>False when the program refused, e.g. because nothing is chosen.</returns>
    Task<bool> PlayAsync();
    Task<bool> PauseAsync();
    Task<bool> NextAsync();
    Task<bool> PreviousAsync();

    /// <summary>In percent. Null when the program has not made any sound since it was opened.</summary>
    int? Volume { get; set; }
}
