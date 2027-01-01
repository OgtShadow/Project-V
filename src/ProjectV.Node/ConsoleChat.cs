using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.Json;
using ProjectV.Contracts;

namespace ProjectV.Node;

/// <summary>Chat with V in the console. All decisions are made in the core, this only shows and sends text.</summary>
public sealed class ConsoleChat : IDisposable
{
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly HttpClient _http;
    private string? _conversation;

    public ConsoleChat(Uri core, string token, TextReader input, TextWriter output)
    {
        (_input, _output) = (input, output);
        // A model on a slow computer may think for minutes, and a question waits for the user.
        _http = new HttpClient { BaseAddress = core, Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public void Dispose() => _http.Dispose();

    /// <summary>Ends when the user types "exit" or closes the input.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _output.WriteLine("Napisz polecenie. „exit” kończy pracę.");
        try
        {
            while (await ReadAsync("> ", cancellationToken) is { } line && line.Trim().ToLowerInvariant() is not ("exit" or "wyjdź"))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                try
                {
                    await TalkAsync(line, cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    _output.WriteLine("Nie mam połączenia z rdzeniem. Sprawdź, czy Docker działa.");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task TalkAsync(string message, CancellationToken cancellationToken)
    {
        var response = await _http.PostAsJsonAsync("/chat", new ChatRequest(message, _conversation), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // The core was restarted and keeps conversations only in memory.
            response = await _http.PostAsJsonAsync("/chat", new ChatRequest(message), cancellationToken);
        }

        while (true)
        {
            response.EnsureSuccessStatusCode();
            var reply = (await response.Content.ReadFromJsonAsync<ChatReply>(cancellationToken))!;
            _conversation = reply.ConversationId;
            if (reply.Question is not { } question)
            {
                _output.WriteLine(reply.Text);
                return;
            }

            await AskAsync(question, cancellationToken);
            response = await _http.GetAsync($"/chat/{_conversation}", cancellationToken);
        }
    }

    private async Task AskAsync(ChatQuestion question, CancellationToken cancellationToken)
    {
        _output.WriteLine($"V chce wykonać: {question.Tool} {JsonSerializer.Serialize(question.Arguments, Readable)}");
        _output.WriteLine($"  t = tak, tym razem;  z = tak, zawsze dla {JsonSerializer.Serialize(question.Always, Readable)};  n = nie");

        string? answer = null;
        while (answer is null)
        {
            var line = await ReadAsync("t/z/n? ", cancellationToken);
            answer = line?.Trim().ToLowerInvariant() switch
            {
                "t" or "tak" => "once",
                "z" or "zawsze" => "always",
                "n" or "nie" or null => "no",
                _ => null,
            };
        }

        using var response = await _http.PostAsJsonAsync($"/actions/{question.ActionId}/decision", new { answer }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            _output.WriteLine("To pytanie już wygasło.");
        else
            response.EnsureSuccessStatusCode();
    }

    private async Task<string?> ReadAsync(string prompt, CancellationToken cancellationToken)
    {
        _output.Write(prompt);
        // Reading from the console cannot be cancelled, so it runs aside.
        return await Task.Run(_input.ReadLine, CancellationToken.None).WaitAsync(cancellationToken);
    }
}
