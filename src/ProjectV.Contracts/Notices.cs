using System.Text.Json;

namespace ProjectV.Contracts;

/// <summary>Messages from the core to the clients of the user. A client opens the connection and only listens; it answers over HTTP.</summary>
public static class ClientProtocol
{
    public const string Path = "/events";

    /// <summary>Core to client: a <see cref="Notice"/>, when a module has something to say by itself.</summary>
    public const string Notice = nameof(Notice);

    /// <summary>Core to client: a <see cref="Contracts.Message"/>, right after it was added to the conversation.</summary>
    public const string Message = nameof(Message);

    /// <summary>Core to client: <see cref="TaskSteps"/>, the whole picture after every change.</summary>
    public const string Steps = nameof(Steps);

    /// <summary>Core to client: <see cref="QueueView"/>, the whole queue after every change.</summary>
    public const string Queue = nameof(Queue);

    /// <summary>Core to client: a <see cref="ChatReply"/> to a command that did not have to wait in the queue.</summary>
    public const string Answer = nameof(Answer);
}

/// <summary>What a module wants to tell the user without being asked, e.g. a reminder.</summary>
/// <param name="Until">For a notice that makes sense only for a moment, e.g. "the computer turns off in a minute". It shows also over a game, and then disappears by itself.</param>
public sealed record ModuleNotice(string Title, string Text, IReadOnlyList<NoticeAction>? Actions = null, DateTimeOffset? Until = null)
{
    /// <summary>MCP notification from a module to its host.</summary>
    public const string Method = "notifications/projectv/notice";
}

/// <summary>A button under the notice. It calls a tool of the same module, like any other action of the user.</summary>
public sealed record NoticeAction(string Label, string Tool, JsonElement Arguments);

/// <summary>Something that V may propose by itself, e.g. when there is little space on the disk. The core decides if and when it is shown.</summary>
/// <param name="Topic">The same each time for the same matter, e.g. "disk C". After the user has closed the hint, the topic is silent for a week.</param>
/// <param name="Title">In the language of the user.</param>
/// <param name="Action">A button with a tool of the same module. It must not be one that needs a consent.</param>
public sealed record Hint(string Topic, string Title, string Text, NoticeAction? Action = null)
{
    /// <summary>Key in the result metadata where the tool puts the list.</summary>
    public const string MetadataKey = "projectv/hints";
}

/// <summary>Kept by the core until the user has closed it.</summary>
public sealed record Notice(string Id, string Module, string Title, string Text, DateTimeOffset At, IReadOnlyList<NoticeAction> Actions, DateTimeOffset? Until = null);
