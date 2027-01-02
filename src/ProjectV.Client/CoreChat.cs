using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.SignalR.Client;
using ProjectV.Contracts;

namespace ProjectV.Client;

/// <summary>The conversation with V over the HTTP interface of the core. Every client of the user is built on it.</summary>
public sealed class CoreChat : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly HttpClient _http;
    private readonly string _token;

    public CoreChat(Uri core, string token)
    {
        // The token would travel in plain text.
        if (core.Scheme != Uri.UriSchemeHttps && !core.IsLoopback)
            throw new ArgumentException($"Adres rdzenia {core} nie jest lokalny, więc musi zaczynać się od https.");

        _token = token;
        // A model on a slow computer may think for minutes, and a question waits for the user.
        _http = new HttpClient { BaseAddress = core, Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public void Dispose() => _http.Dispose();

    /// <returns>The answer or the first question. After a question ask for <see cref="NextAsync"/>.</returns>
    public async Task<ChatReply> SendAsync(string message, CancellationToken cancellationToken)
    {
        while (true)
        {
            var response = await _http.PostAsJsonAsync("/chat", new ChatRequest(message), cancellationToken);
            if (response.StatusCode != HttpStatusCode.Conflict)
                return await ReadAsync(response, cancellationToken);
            // Another program of the user, e.g. the console, talks to V now.
            response.Dispose();
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }
    }

    /// <summary>Gives V a command that waits for its turn.</summary>
    /// <returns>The answer when the command was done at once, otherwise null. Then the answer comes with the steps.</returns>
    public async Task<string?> QueueAsync(string message, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync("/queue", new ChatRequest(message), cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            return (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("error").GetString();
        response.EnsureSuccessStatusCode();
        return response.StatusCode == HttpStatusCode.Accepted ? null : (await response.Content.ReadFromJsonAsync<ChatReply>(Json, cancellationToken))!.Text;
    }

    public async Task PauseQueueAsync(bool pause, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync(pause ? "/queue/pause" : "/queue/resume", null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Does nothing when the command has started already.</summary>
    /// <param name="place">New place, counted from 0. Null removes the command.</param>
    public async Task MoveInQueueAsync(long number, int? place, CancellationToken cancellationToken)
    {
        using var response = place is { } to
            ? await _http.PostAsJsonAsync($"/queue/{number}/move", new MoveRequest(to), cancellationToken)
            : await _http.DeleteAsync($"/queue/{number}", cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();
    }

    /// <summary>Waits until the question is answered or expires, and returns what V says next.</summary>
    public async Task<ChatReply> NextAsync(CancellationToken cancellationToken) =>
        await ReadAsync(await _http.GetAsync("/chat", cancellationToken), cancellationToken);

    /// <summary>Ends the answer of V. Does nothing when V is not busy.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync("/chat/stop", null, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Conflict)
            response.EnsureSuccessStatusCode();
    }

    /// <summary>Earlier messages, oldest first.</summary>
    /// <param name="before">Only messages with a lower number.</param>
    /// <param name="search">Only messages with these words.</param>
    public async Task<IReadOnlyList<Message>> MessagesAsync(long? before, string? search, CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<List<Message>>($"/messages?before={before ?? long.MaxValue}&search={Uri.EscapeDataString(search ?? "")}", Json, cancellationToken))!;

    /// <summary>The newest messages of the user, oldest first.</summary>
    public async Task<IReadOnlyList<Message>> SaidAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<List<Message>>("/messages?kind=User&count=200", Json, cancellationToken))!;

    /// <summary>What can still be undone, newest first.</summary>
    public async Task<IReadOnlyList<DoneAction>> UndoableAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<List<DoneAction>>("/undo", cancellationToken))!;

    /// <returns>Null after success, otherwise the reason of the failure.</returns>
    public async Task<string?> UndoAsync(string actionId, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync($"/undo/{actionId}", null, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            return "tego nie da się już cofnąć.";
        response.EnsureSuccessStatusCode();
        return Problem(await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken));
    }

    /// <summary>Undoes everything that was done for one message.</summary>
    /// <returns>What V says about it.</returns>
    public async Task<string> UndoGroupAsync(string group, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync($"/undo/groups/{group}", null, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            return "Tego nie da się już cofnąć.";
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("text").GetString()!;
    }

    public async Task<ContextUse> ContextAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<ContextUse>("/chat/context", cancellationToken))!;

    /// <returns>Null when nobody has said anything since the core started.</returns>
    private async Task<TaskSteps?> StepsAsync(CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync("/chat/steps", cancellationToken);
        response.EnsureSuccessStatusCode();
        return response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<TaskSteps>(Json, cancellationToken);
    }

    /// <summary>For the sections of the window, which show what the core says as it is.</summary>
    /// <returns>Null when there is no such thing any more.</returns>
    public async Task<JsonElement?> AskAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent)
            return null;
        if (response.StatusCode != HttpStatusCode.BadRequest) // it has the reason, in "error"
            response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    /// <summary>Writes everything that V has learned, as a zip.</summary>
    public async Task BackupAsync(Stream target, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync("/backup", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(target, cancellationToken);
    }

    /// <returns>Null after success, otherwise what is wrong with the copy. After success the core starts again.</returns>
    public async Task<string?> RestoreAsync(Stream copy, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync("/restore", new StreamContent(copy), cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("error").GetString();
        response.EnsureSuccessStatusCode();
        return null;
    }

    public async Task<IReadOnlyList<ChatCommand>> CommandsAsync(CancellationToken cancellationToken) =>
        (await _http.GetFromJsonAsync<List<ChatCommand>>("/chat/commands", cancellationToken))!;

    /// <returns>False when the question does not wait any more.</returns>
    public async Task<bool> AnswerAsync(string actionId, ConsentAnswer answer, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(
            $"/actions/{actionId}/decision", new { answer = answer.ToString().ToLowerInvariant() }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    /// <returns>Null when the core does not answer.</returns>
    public async Task<CoreHealth?> CheckAsync(CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            return await _http.GetFromJsonAsync<CoreHealth>("/health", limit.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    /// <summary>Listens to the core until the connection ends. Messages and notices from before come first.</summary>
    /// <param name="onNotice">Notices that were not closed yet. The same one may come twice.</param>
    /// <param name="onMessage">The newest messages. The same one may come twice, and not always in order.</param>
    /// <param name="onSteps">What V does now, and if it has just changed. Null when the core knows nothing. An older picture may come late.</param>
    /// <param name="onAnswer">An answer to a command that did not have to wait.</param>
    /// <param name="onQueue">What waits. An older picture may come late.</param>
    public async Task ListenAsync(Action<Notice> onNotice, Action<Message> onMessage, Action<TaskSteps?, bool> onSteps, Action<QueueView> onQueue, Action<ChatReply> onAnswer, CancellationToken cancellationToken)
    {
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_http.BaseAddress!, ClientProtocol.Path), o => o.AccessTokenProvider = () => Task.FromResult<string?>(_token))
            .WithServerTimeout(TimeSpan.FromSeconds(15))
            .WithKeepAliveInterval(TimeSpan.FromSeconds(5))
            .AddJsonProtocol(o => o.PayloadSerializerOptions = Json)
            .Build();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        connection.On(ClientProtocol.Notice, onNotice);
        connection.On(ClientProtocol.Message, onMessage);
        connection.On<TaskSteps>(ClientProtocol.Steps, task => onSteps(task, true));
        connection.On(ClientProtocol.Queue, onQueue);
        connection.On(ClientProtocol.Answer, onAnswer);

        await connection.StartAsync(cancellationToken);
        // After the start, so that nothing is lost between the two.
        foreach (var notice in (await _http.GetFromJsonAsync<List<Notice>>("/notices", cancellationToken))!)
            onNotice(notice);
        foreach (var message in await MessagesAsync(null, null, cancellationToken))
            onMessage(message);
        onSteps(await StepsAsync(cancellationToken), false);
        onQueue((await _http.GetFromJsonAsync<QueueView>("/queue", Json, cancellationToken))!);
        await closed.Task.WaitAsync(cancellationToken);
    }

    public async Task CloseNoticeAsync(string id, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsync($"/notices/{id}/seen", null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Calls a tool without the model.</summary>
    /// <returns>Null after success, otherwise the reason of the failure.</returns>
    public async Task<string?> RunToolAsync(string tool, JsonElement arguments, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync($"/tools/{tool}", arguments, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return $"Nie ma narzędzia {tool}.";
        response.EnsureSuccessStatusCode();
        return Problem(await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken));
    }

    private static string? Problem(JsonElement outcome) =>
        outcome.GetProperty("state").GetString() == "done" ? null : outcome.GetProperty("text").GetString();

    private async Task<ChatReply> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<ChatReply>(cancellationToken))!;
        }
    }
}

/// <summary>Something that V did and can undo.</summary>
/// <param name="GroupId">The same for everything that was done for one message.</param>
public sealed record DoneAction(string ActionId, string GroupId, string Title, DateTimeOffset At);

public enum ConsentAnswer { Once, Always, No }

/// <param name="Model">True when the program that runs the model answers.</param>
/// <param name="Node">True when the computer of the user is connected.</param>
public sealed record CoreHealth(bool Model, bool Node);
