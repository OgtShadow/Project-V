using System.Text.Json;

namespace ProjectV.Contracts;

/// <summary>There is one conversation, so a message needs no identifier.</summary>
public sealed record ChatRequest(string? Message);

/// <summary>Either the answer of V or a question. After the decision the client asks for the next reply.</summary>
/// <param name="ModelAvailable">False when the model did not answer, so only the commands work.</param>
public sealed record ChatReply(string? Text, ChatQuestion? Question = null, bool ModelAvailable = true);

/// <summary>An action that waits for the user.</summary>
/// <param name="Always">Arguments that a standing grant would be limited to.</param>
public sealed record ChatQuestion(string ActionId, string Tool, JsonElement Arguments, JsonElement Always);

public enum MessageKind
{
    User,
    V,

    /// <summary>V forgot everything above, except what this text says.</summary>
    Summary,

    /// <summary>V forgot everything above, because the user asked for it.</summary>
    Topic,
}

/// <summary>One entry of the conversation. Later ones have higher numbers.</summary>
public sealed record Message(long Number, MessageKind Kind, string Text, DateTimeOffset At);

/// <summary>How much of the conversation the model can still remember.</summary>
/// <param name="Used">Tokens. Null when V does not know, e.g. right after a summary.</param>
public sealed record ContextUse(int? Used, int Size);

/// <summary>A command that starts with "/" and works without the model.</summary>
public sealed record ChatCommand(string Name, string Description);
