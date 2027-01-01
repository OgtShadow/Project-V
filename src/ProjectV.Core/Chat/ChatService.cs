using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;
using OllamaSharp.Models.Exceptions;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Modules;

namespace ProjectV.Core.Chat;

/// <summary>Conversations with the local model. They are kept in memory until the core stops.</summary>
public sealed class ChatService : IDisposable
{
    private const int MaxConversations = 20;
    private const int MaxToolRounds = 10;
    private const int MaxAnswerTokens = 1024; // a model that repeats itself would never stop, and everyone else waits for it

    private const string Instructions = """
        You are V, a personal assistant that runs locally on the user's computer.
        Reply briefly, in the language of the user, usually Polish.
        Talk to the user directly. You do not know their gender, so use neutral forms: no "Pan" or "Pani", and "nie było zgody" instead of "nie zgodziłeś się".
        Use the tools to act and to check facts. Never say that you did something unless a tool confirmed it.
        Call the tool at once, in the same reply. Never end a reply with a promise such as "I am checking".
        The user also acts outside this chat, so programs and values may have changed since your last reply. Every request to open, close or check something needs a new tool call, also when you did the same a moment ago.
        Polish names are often inflected. Pass the base form to tools: "otwórz discorda" means the app "discord".
        If a tool failed, say so and do not try another way around it.
        If the user did not agree to an action, only confirm that nothing was done. The system asks for consent, so never ask for it yourself.
        If no tool fits the request, say that you cannot do it yet.
        """;

    private sealed class Conversation(string id, AgentSession session)
    {
        public string Id { get; } = id;
        public AgentSession Session { get; } = session;
        public Task Turn { get; set; } = Task.CompletedTask;
        public Channel<ChatReply> Replies { get; set; } = Channel.CreateUnbounded<ChatReply>();
        public DateTime LastUsed { get; set; }
    }

    private readonly CoreSettings _settings;
    private readonly IToolCatalog _tools;
    private readonly WaitingActions _actions;
    private readonly BasicCommands _commands;
    private readonly CancellationToken _stopping;
    private readonly ILogger<ChatService> _log;
    private readonly HttpClient _http;
    private readonly AIAgent _agent;
    private readonly ConcurrentDictionary<string, Conversation> _conversations = new();

    public ChatService(
        CoreSettings settings, IToolCatalog tools, WaitingActions actions, BasicCommands commands,
        IHostApplicationLifetime lifetime, ILogger<ChatService> log)
    {
        (_settings, _tools, _actions, _commands, _stopping, _log) = (settings, tools, actions, commands, lifetime.ApplicationStopping, log);

        // The first answer may have to wait until the model is loaded into memory.
        _http = new HttpClient { BaseAddress = settings.OllamaUrl, Timeout = TimeSpan.FromMinutes(5) };
        _agent = new ChatClientBuilder(new OllamaApiClient(_http, settings.Model))
            .UseFunctionInvocation(configure: c => c.MaximumIterationsPerRequest = MaxToolRounds)
            .Use(DropCallsOfCutAnswerAsync, null)
            .Build()
            .AsAIAgent(instructions: Instructions, name: "V");
    }

    /// <returns>The first reply, or null when the conversation is still busy with the previous message.</returns>
    /// <exception cref="KeyNotFoundException">There is no such conversation.</exception>
    public async Task<ChatReply?> SendAsync(string message, string? conversationId, CancellationToken cancellationToken)
    {
        var conversation = conversationId is null ? await CreateAsync() : _conversations[conversationId];
        Channel<ChatReply> replies;
        lock (conversation)
        {
            if (!conversation.Turn.IsCompleted)
                return null;
            replies = conversation.Replies = Channel.CreateUnbounded<ChatReply>();
            conversation.LastUsed = DateTime.UtcNow;
            conversation.Turn = Task.Run(() => AnswerAsync(conversation, replies.Writer, message), CancellationToken.None);
        }

        return await replies.Reader.ReadAsync(cancellationToken);
    }

    /// <summary>Waits for the next question or the answer. Null when there is nothing to wait for.</summary>
    /// <exception cref="KeyNotFoundException">There is no such conversation.</exception>
    public async Task<ChatReply?> NextAsync(string conversationId, CancellationToken cancellationToken)
    {
        var replies = _conversations[conversationId].Replies.Reader;
        return await replies.WaitToReadAsync(cancellationToken) && replies.TryRead(out var reply) ? reply : null;
    }

    public void Dispose() => _http.Dispose();

    private async Task<Conversation> CreateAsync()
    {
        foreach (var old in _conversations.Values.Where(c => c.Turn.IsCompleted).OrderByDescending(c => c.LastUsed).Skip(MaxConversations - 1))
            _conversations.TryRemove(old.Id, out _);

        var conversation = new Conversation(Guid.NewGuid().ToString("N"), await _agent.CreateSessionAsync());
        return _conversations[conversation.Id] = conversation;
    }

    private async Task AnswerAsync(Conversation conversation, ChannelWriter<ChatReply> replies, string message)
    {
        ChatReply reply;
        try
        {
            reply = new(conversation.Id, await _commands.TryRunAsync(message, _stopping) ?? await AskModelAsync(conversation, replies, message));
        }
        catch (Exception ex) when (ex is ResponseError or HttpRequestException { StatusCode: not null })
        {
            // Ollama answered, so the address is right. The usual reason is a model that is not installed or does not support tools.
            _log.LogWarning("Ollama odrzuciła zapytanie: {Reason}", ex.Message);
            reply = Unavailable($"Ollama działa, ale nie może użyć modelu {_settings.Model}. Sprawdź nazwę w „ollama list” i OLLAMA_MODEL w pliku .env.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OllamaException)
        {
            _log.LogWarning("Model nie odpowiedział: {Reason}", ex.Message);
            reply = Unavailable($"Model nie odpowiada pod adresem {_settings.OllamaUrl}. Sprawdź, czy Ollama działa.");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Błąd rozmowy");
            reply = new(conversation.Id, $"Coś poszło nie tak: {ex.Message}");
        }

        replies.TryWrite(reply);
        replies.Complete();

        ChatReply Unavailable(string reason) =>
            new(conversation.Id, $"{reason}\nBez modelu działają: {BasicCommands.Help}.", ModelAvailable: false);
    }

    /// <summary>An answer cut by the limit may be wrong in any part, so nothing it asks for is done.</summary>
    private static async Task<ChatResponse> DropCallsOfCutAnswerAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options, IChatClient model, CancellationToken cancellationToken)
    {
        var response = await model.GetResponseAsync(messages, options, cancellationToken);
        if (response.FinishReason == ChatFinishReason.Length)
        {
            foreach (var message in response.Messages)
                message.Contents = [.. message.Contents.Where(c => c is not FunctionCallContent)];
        }

        return response;
    }

    private async Task<string> AskModelAsync(Conversation conversation, ChannelWriter<ChatReply> replies, string message)
    {
        // Everything done for one message can be undone together.
        var group = Guid.CreateVersion7().ToString();

        Task<ActionOutcome> RunAsync(string tool, IReadOnlyDictionary<string, object?> arguments) =>
            _actions.RunToEndAsync(new(tool, arguments, "chat", group), action =>
            {
                var always = GrantStore.ScopeOf(_tools.Find(tool)!, arguments);
                replies.TryWrite(new(conversation.Id, null, new ChatQuestion(
                    action.Id, tool, JsonSerializer.SerializeToElement(arguments), JsonSerializer.Deserialize<JsonElement>(always))));
            });

        var options = new ChatOptions { MaxOutputTokens = MaxAnswerTokens, Tools = [.. _tools.List().Select(t => new ModuleFunction(t, RunAsync))] };
        options.AddOllamaOption(OllamaOption.Think, _settings.Think);
        options.AddOllamaOption(OllamaOption.NumCtx, _settings.Context); // without it every model has its own, often small, limit

        var response = await _agent.RunAsync(message, conversation.Session, new ChatClientAgentRunOptions(options), _stopping);
        if (response.FinishReason == ChatFinishReason.Length)
        {
            _log.LogWarning("Model przekroczył limit {Limit} tokenów odpowiedzi", MaxAnswerTokens);
            return $"{response.Text.Trim()}\n(Przerywam, bo odpowiedź była za długa.)".Trim();
        }

        return string.IsNullOrWhiteSpace(response.Text)
            ? "Model nie dał odpowiedzi. Spróbuj inaczej sformułować polecenie."
            : response.Text.Trim();
    }
}
