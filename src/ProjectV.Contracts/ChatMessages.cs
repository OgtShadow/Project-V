using System.Text.Json;

namespace ProjectV.Contracts;

/// <summary>There is one conversation, so a message needs no identifier.</summary>
public sealed record ChatRequest(string? Message);

/// <summary>Either the answer of V or a question. After the decision the client asks for the next reply.</summary>
/// <param name="ModelAvailable">False when the model did not answer, so only the commands work.</param>
/// <param name="Group">Set when what was done for the message can be undone together.</param>
public sealed record ChatReply(string? Text, ChatQuestion? Question = null, bool ModelAvailable = true, string? Group = null);

/// <summary>An action that waits for the user.</summary>
/// <param name="Title">What will be done, for the user.</param>
/// <param name="Details">Arguments that the title does not show.</param>
/// <param name="Preview">What exactly would be done, when it does not follow from the title.</param>
/// <param name="Always">What a standing grant would cover, for the user.</param>
/// <param name="For">The waiting command that the question is about. Null when V does it now.</param>
/// <param name="CanUndo">True when the module has a way back.</param>
/// <param name="DespiteGrant">V asks although the user gave a standing grant, because it has just read a text of somebody else.</param>
/// <param name="Button">Name of the action on the button. Null when the module has none.</param>
public sealed record ChatQuestion(
    string ActionId, string Tool, JsonElement Arguments, string Title, IReadOnlyDictionary<string, string> Details, string Always, string? Button,
    string? Preview = null, bool CanUndo = false, string? For = null, bool DespiteGrant = false);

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
/// <param name="Group">What V did for this answer. It can be undone together, if it was not undone yet.</param>
public sealed record Message(long Number, MessageKind Kind, string Text, DateTimeOffset At, string? Group = null);

/// <summary>How much of the conversation the model can still remember.</summary>
/// <param name="Used">Tokens. Null when V does not know, e.g. right after a summary.</param>
public sealed record ContextUse(int? Used, int Size);

/// <summary>A command that starts with "/" and works without the model.</summary>
public sealed record ChatCommand(string Name, string Description);
