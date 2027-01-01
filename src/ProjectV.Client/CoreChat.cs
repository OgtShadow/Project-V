using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using ProjectV.Contracts;

namespace ProjectV.Client;

/// <summary>One conversation with V over the HTTP interface of the core. Every client of the user is built on it.</summary>
public sealed class CoreChat : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _token;
    private string? _conversation;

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
        var response = await _http.PostAsJsonAsync("/chat", new ChatRequest(message, _conversation), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // The core was restarted and keeps conversations only in memory.
            response = await _http.PostAsJsonAsync("/chat", new ChatRequest(message), cancellationToken);
        }

        return await ReadAsync(response, cancellationToken);
    }

    /// <summary>Waits until the question is answered or expires, and returns what V says next.</summary>
    public async Task<ChatReply> NextAsync(CancellationToken cancellationToken) =>
        await ReadAsync(await _http.GetAsync($"/chat/{_conversation}", cancellationToken), cancellationToken);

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

    /// <summary>Listens to the core until the connection ends. Notices that were not closed yet come first, also old ones.</summary>
    /// <param name="onNotice">The same notice may come twice.</param>
    public async Task ListenAsync(Action<Notice> onNotice, CancellationToken cancellationToken)
    {
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_http.BaseAddress!, ClientProtocol.Path), o => o.AccessTokenProvider = () => Task.FromResult<string?>(_token))
            .WithServerTimeout(TimeSpan.FromSeconds(15))
            .WithKeepAliveInterval(TimeSpan.FromSeconds(5))
            .Build();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        connection.On(ClientProtocol.Notice, onNotice);

        await connection.StartAsync(cancellationToken);
        // After the start, so that nothing is lost between the two.
        foreach (var notice in (await _http.GetFromJsonAsync<List<Notice>>("/notices", cancellationToken))!)
            onNotice(notice);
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
        var outcome = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return outcome.GetProperty("state").GetString() == "done" ? null : outcome.GetProperty("text").GetString();
    }

    private async Task<ChatReply> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using (response)
        {
            response.EnsureSuccessStatusCode();
            var reply = (await response.Content.ReadFromJsonAsync<ChatReply>(cancellationToken))!;
            _conversation = reply.ConversationId;
            return reply;
        }
    }
}

public enum ConsentAnswer { Once, Always, No }

/// <param name="Model">True when the program that runs the model answers.</param>
/// <param name="Node">True when the computer of the user is connected.</param>
public sealed record CoreHealth(bool Model, bool Node);
