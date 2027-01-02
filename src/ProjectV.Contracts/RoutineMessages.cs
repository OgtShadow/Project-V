using System.Text.Json;

namespace ProjectV.Contracts;

/// <param name="AlwaysAsk">V asks before this step also when the user agreed to the whole routine for good.</param>
/// <param name="Title">What the step does, for the user. Only in answers of the core.</param>
public sealed record RoutineStep(string Tool, IReadOnlyDictionary<string, JsonElement> Arguments, bool AlwaysAsk = false, string? Title = null);

/// <summary>When a routine starts by itself, in the time of the user.</summary>
/// <param name="Days">1 is Monday and 7 is Sunday.</param>
/// <param name="Time">E.g. "08:00".</param>
public sealed record RoutineSchedule(IReadOnlyList<int> Days, string Time);

/// <summary>What the user wants to keep.</summary>
/// <param name="Phrases">Messages that start the routine, next to its name.</param>
public sealed record RoutineDraft(string? Name, IReadOnlyList<string>? Phrases, IReadOnlyList<RoutineStep>? Steps, RoutineSchedule? Schedule = null);

/// <summary>Steps from several modules that one sentence starts, without the model.</summary>
/// <param name="Granted">The user has agreed to it for good.</param>
/// <param name="Next">When it starts by itself.</param>
public sealed record Routine(string Id, string Name, IReadOnlyList<string> Phrases, IReadOnlyList<RoutineStep> Steps, bool Granted = false,
    RoutineSchedule? Schedule = null, DateTimeOffset? Next = null);
