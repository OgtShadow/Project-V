using System.Text.Json;

namespace ProjectV.Contracts;

/// <param name="ConversationId">Null starts a new conversation.</param>
public sealed record ChatRequest(string? Message, string? ConversationId = null);

/// <summary>Either the answer of V or a question. After the decision the client asks for the next reply.</summary>
/// <param name="ModelAvailable">False when the model did not answer, so only the basic commands work.</param>
public sealed record ChatReply(string ConversationId, string? Text, ChatQuestion? Question = null, bool ModelAvailable = true);

/// <summary>An action that waits for the user.</summary>
/// <param name="Always">Arguments that a standing grant would be limited to.</param>
public sealed record ChatQuestion(string ActionId, string Tool, JsonElement Arguments, JsonElement Always);
