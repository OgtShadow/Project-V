namespace ProjectV.Contracts;

public enum QueuedConsent
{
    /// <summary>V has not checked yet, or the plan depends on earlier steps, so it may still ask.</summary>
    Unknown,
    NotNeeded,
    Asking,
    Given,
}

/// <summary>A command that waits until V has done the earlier ones.</summary>
/// <param name="Question">Set while V asks about this command.</param>
public sealed record QueuedCommand(
    long Number, string Text, DateTimeOffset At, QueuedConsent Consent = QueuedConsent.Unknown, ChatQuestion? Question = null);

/// <param name="Version">Grows with every change, so a client can skip an older picture that came late.</param>
/// <param name="Paused">True after a stop, after a failure of the model and after a restart with something in the queue.</param>
public sealed record QueueView(long Version, bool Paused, IReadOnlyList<QueuedCommand> Commands);

/// <param name="Place">Counted from 0.</param>
public sealed record MoveRequest(int Place);
