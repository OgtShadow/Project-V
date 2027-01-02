namespace ProjectV.Contracts;

public enum StepState
{
    Working,

    /// <summary>Waits for the consent of the user.</summary>
    Asking,
    Done,
    Failed,

    /// <summary>The user did not agree or did not answer.</summary>
    Declined,
}

/// <param name="Title">For the user, e.g. "Otwarcie programu spotify".</param>
public sealed record Step(string Title, StepState State);

public enum TaskPhase
{
    Working,

    /// <summary>The user pressed stop, and the current step still runs.</summary>
    Stopping,
    Done,

    /// <summary>Ended before the answer, by the user or by an error.</summary>
    Stopped,
}

/// <summary>What V does, or has done, for the newest message. The model decides after every step what is next, so the number of steps is not known.</summary>
/// <param name="Number">Grows with every change, so a client can skip an older picture that came late.</param>
/// <param name="Group">Everything that can be undone together.</param>
/// <param name="Task">The message of the user.</param>
/// <param name="Question">Set while V waits for the consent of the user.</param>
/// <param name="Answer">Set when the task has ended.</param>
public sealed record TaskSteps(
    long Number, string Group, string Task, TaskPhase Phase, IReadOnlyList<Step> Steps, ChatQuestion? Question = null, ChatReply? Answer = null)
{
    public bool Ended => Phase is TaskPhase.Done or TaskPhase.Stopped;
}
