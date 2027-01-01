using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProjectV.Client;
using ProjectV.Contracts;
using ProjectV.Core;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Notices;
using ProjectV.ModuleHost;
using ProjectV.Node;

namespace ProjectV.Tests;

/// <summary>The console talks to a real core. Only the answers of the model are scripted, over the HTTP interface of Ollama.</summary>
public sealed class ChatTests : IAsyncLifetime
{
    private const string Token = "0123456789abcdef0123456789abcdef";

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-chat-").FullName;
    private readonly ConcurrentQueue<JsonObject> _script = new();
    private readonly ConcurrentQueue<JsonNode> _requests = new();
    private WebApplication _ollama = null!;
    private WebApplication _core = null!;
    private ModuleRegistry _modules = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _ollama = builder.Build();
        _ollama.MapPost("/api/chat", async (HttpContext context) =>
        {
            _requests.Enqueue((await JsonNode.ParseAsync(context.Request.Body))!);
            return _script.TryDequeue(out var message)
                ? Results.Text(new JsonObject { ["model"] = "m", ["message"] = message, ["done"] = true, ["done_reason"] = message["tooLong"] is null ? "stop" : "length" }.ToJsonString() + "\n", "application/x-ndjson")
                : Results.Json(new { error = "model 'm' not found" }, statusCode: 404);
        });
        await _ollama.StartAsync();

        var sample = Path.Combine(_folder, "modules", "sample");
        Repository.CopySampleModule(sample);
        var manifest = Path.Combine(sample, ModuleManifest.FileName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"desktop\"", "\"core\""));
        _modules = await ModuleRegistry.LoadAsync(Path.Combine(_folder, "modules"), RunsOn.Core);

        _core = CoreApp.Build(new(Token, Path.Combine(_folder, "data"), new Uri(_ollama.Urls.First()), "m", false, 32768, "http://127.0.0.1:0"), _modules);
        await _core.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _core.StopAsync();
        await _core.DisposeAsync();
        await _modules.DisposeAsync();
        await _ollama.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Repository.DeleteFolder(_folder);
    }

    private void ModelSays(string text) => _script.Enqueue(new JsonObject { ["role"] = "assistant", ["content"] = text });

    private void ModelCalls(string tool, JsonObject arguments) => _script.Enqueue(new JsonObject
    {
        ["role"] = "assistant",
        ["content"] = "",
        ["tool_calls"] = new JsonArray(new JsonObject { ["function"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments } }),
    });

    /// <summary>What the console shows after the user types these lines.</summary>
    private async Task<string> TypeAsync(params string[] lines)
    {
        var output = new StringWriter();
        using var chat = new ConsoleChat(new Uri(_core.Urls.First()), Token, new StringReader(string.Join('\n', lines)), output);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await chat.RunAsync(limit.Token);
        Assert.False(limit.IsCancellationRequested, output.ToString());
        return output.ToString();
    }

    /// <summary>The result of the last tool, as the model got it.</summary>
    private string LastToolResult() =>
        _requests.Last()["messages"]!.AsArray().Last(m => (string?)m!["role"] == "tool")!["content"]!.ToString();

    [Fact]
    public async Task Model_uses_a_tool_and_remembers_the_conversation()
    {
        ModelCalls("sample_echo", new() { ["text"] = "zażółć" });
        ModelSays("Gotowe.");
        ModelSays("Pamiętam.");

        var output = await TypeAsync("powtórz zażółć", "co było?");

        Assert.Contains("Gotowe.", output);
        Assert.Contains("Pamiętam.", output);
        Assert.Contains("zażółć", LastToolResult());
        Assert.Contains("powtórz zażółć", _requests.Last()["messages"]!.AsArray().Select(m => m!["content"]!.ToString()));
        Assert.Contains("sample_echo", _requests.First()["tools"]!.AsArray().Select(t => t!["function"]!["name"]!.ToString()));
        Assert.False((bool)_requests.First()["think"]!);
        Assert.Equal(32768, (int)_requests.First()["options"]!["num_ctx"]!);
    }

    /// <summary>The same conversation through the client of the window.</summary>
    private async Task<AssistantView> UntilAsync(Assistant assistant, Func<AssistantView, bool> condition)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!condition(assistant.View))
            await Task.Delay(10, limit.Token);
        return assistant.View;
    }

    private static IEnumerable<string> Lines(AssistantView view) => view.Lines.Select(l => (l.FromUser ? "> " : "") + l.Text);

    [Fact]
    public async Task Window_keeps_one_conversation_and_runs_commands_in_order()
    {
        ModelSays("Jeden.");
        ModelSays("Dwa.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Send("pierwsze");
        assistant.Send(" ");
        assistant.Send("drugie");
        Assert.Equal(2, assistant.Waiting);

        assistant.Start();
        var view = await UntilAsync(assistant, v => v.Lines.Count == 4);

        Assert.Equal(["> pierwsze", "> drugie", "Jeden.", "Dwa."], Lines(view));
        Assert.Equal(AssistantStatus.Ready, view.Status);
        Assert.Equal(0, assistant.Waiting);
        Assert.Contains("pierwsze", _requests.Last()["messages"]!.AsArray().Select(m => m!["content"]!.ToString()));
    }

    [Fact]
    public async Task Window_asks_for_consent_and_an_old_button_answers_nothing()
    {
        ModelCalls("sample_clear", new() { ["text"] = "żart" });
        ModelSays("Zrobione.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("wyczyść");

        var question = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        Assert.Equal(AssistantStatus.Asking, assistant.View.Status);
        Assert.Equal("sample_clear", question.Tool);
        await assistant.AnswerAsync(question.ActionId, ConsentAnswer.Once);
        var view = await UntilAsync(assistant, v => v.Status == AssistantStatus.Ready);
        Assert.Null(view.Question);
        Assert.Equal("Zrobione.", view.Lines[^1].Text);

        await assistant.AnswerAsync(question.ActionId, ConsentAnswer.Always);
        Assert.Equal("To pytanie już wygasło.", assistant.View.Lines[^1].Text);
        Assert.Empty(_core.Services.GetRequiredService<GrantStore>().Active());
    }

    [Fact]
    public async Task Window_knows_when_the_core_goes_away()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        await UntilAsync(assistant, v => v.Status == AssistantStatus.NoModel); // the scripted Ollama has no start page

        await _core.StopAsync();
        assistant.Send("jesteś?");
        var view = await UntilAsync(assistant, v => v.Lines.Count == 2);

        Assert.Equal(AssistantStatus.NoCore, view.Status);
        Assert.Contains("Nie mam połączenia z rdzeniem", view.Lines[^1].Text);
    }

    [Fact]
    public async Task Notice_of_a_module_reaches_the_window_and_waits_until_it_is_closed()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        await chat.RunToolAsync("sample_notice", JsonSerializer.SerializeToElement(new { text = "pierwsze" }), default);
        await UntilStoredAsync(1);

        using (var early = new Assistant(chat))
        {
            early.Start(); // the window was closed when the notice came
            Assert.Equal("pierwsze", (await UntilAsync(early, v => v.Notices.Count == 1)).Notices[0].Text);
            await chat.RunToolAsync("sample_notice", JsonSerializer.SerializeToElement(new { text = "drugie" }), default);
            var notices = (await UntilAsync(early, v => v.Notices.Count == 2)).Notices;
            Assert.Equal(["Zapisz"], notices[1].Actions.Select(a => a.Label)); // the button for another module was removed

            await early.CloseNoticeAsync(notices[0].Id);
            await early.CloseNoticeAsync(notices[1].Id, action: 0);
            Assert.Empty(early.View.Notices);
            Assert.Empty(early.View.Lines);
        }

        Assert.Empty(_core.Services.GetRequiredService<NoticeStore>().Unseen());
        var saved = _core.Services.GetRequiredService<ActionJournal>().Latest(1)[0];
        Assert.Equal(("sample_set", ActionState.Done), (saved.Tool, saved.State));

        async Task UntilStoredAsync(int count)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (_core.Services.GetRequiredService<NoticeStore>().Unseen().Count < count)
                await Task.Delay(10, limit.Token);
        }
    }

    [Fact]
    public async Task Tool_call_from_a_cut_answer_is_not_run()
    {
        ModelCalls("sample_echo", new() { ["text"] = "pierwszy" }); // the limit is for one answer, so the first call is done
        ModelCalls("sample_echo", new() { ["text"] = "drugi" });
        _script.Last()["tooLong"] = true;

        var output = await TypeAsync("powtórz dwa razy");

        Assert.Contains("odpowiedź była za długa", output);
        Assert.Equal(2, _requests.Count);
        Assert.Contains("pierwszy", LastToolResult());
        Assert.Single(_core.Services.GetRequiredService<ActionJournal>().Latest(50));
    }

    [Fact]
    public async Task Too_long_answer_is_cut_and_V_says_so()
    {
        _script.Enqueue(new JsonObject { ["role"] = "assistant", ["content"] = "tak tak tak", ["tooLong"] = true });

        var output = await TypeAsync("opowiedz coś");

        Assert.Contains("tak tak tak", output);
        Assert.Contains("odpowiedź była za długa", output);
        Assert.Equal(1024, (int)_requests.First()["options"]!["num_predict"]!);
    }

    [Theory]
    [InlineData("t", "Cleared: żart.")]
    [InlineData("n", "Not done")]
    public async Task User_decides_about_an_irreversible_action(string answer, string result)
    {
        ModelCalls("sample_clear", new() { ["reason"] = "żart" });
        ModelSays("Koniec.");

        var output = await TypeAsync("wyczyść", "co?", answer);

        Assert.Contains("""V chce wykonać: sample_clear {"reason":"żart"}""", output);
        Assert.Contains("Koniec.", output);
        Assert.Contains(result, LastToolResult());
    }

    [Fact]
    public async Task Standing_grant_is_used_listed_and_revoked()
    {
        for (var i = 0; i < 3; i++)
        {
            ModelCalls("sample_clear", new() { ["reason"] = "ż" });
            ModelSays("Koniec.");
        }

        var output = await TypeAsync("wyczyść", "z", "wyczyść", "pokaż zgody", "odwołaj zgodę 1", "Pokaż zgody.", "wyczyść", "n");

        Assert.Equal(2, output.Split("V chce wykonać").Length - 1);
        Assert.Contains("""1. sample_clear {"reason":"ż"}""", output);
        Assert.Contains("""Odwołana zgoda: sample_clear {"reason":"ż"}""", output);
        Assert.Contains("Nie ma stałych zgód.", output);
    }

    [Fact]
    public async Task Without_the_model_V_says_so_and_undo_still_works()
    {
        ModelCalls("sample_set", new() { ["value"] = "a" });
        ModelCalls("sample_set", new() { ["value"] = "b" });
        ModelSays("Ustawione.");
        Assert.Contains("Ustawione.", await TypeAsync("ustaw a, potem b"));

        Assert.Contains("nie może użyć modelu m", await TypeAsync("cześć"));
        await _ollama.StopAsync();
        var output = await TypeAsync("cześć", "cofnij", "cofnij wszystko", "cofnij");

        Assert.Contains("Model nie odpowiada", output);
        Assert.Contains("""Cofnięte: sample_set {"value":"b"}""", output);
        Assert.Contains("""Cofnięte: sample_set {"value":"a"}""", output);
        Assert.Contains("Nie ma nic do cofnięcia.", output);
    }

    [Fact]
    public async Task Busy_conversation_refuses_the_next_message()
    {
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        ModelSays("Koniec.");
        using var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);

        var asked = await http.PostAsJsonAsync("/chat", new ChatRequest("wyczyść"));
        Assert.Equal(202, (int)asked.StatusCode);
        var reply = (await asked.Content.ReadFromJsonAsync<ChatReply>())!;
        Assert.Equal(409, (int)(await http.PostAsJsonAsync("/chat", new ChatRequest("i co?", reply.ConversationId))).StatusCode);

        await http.PostAsJsonAsync($"/actions/{reply.Question!.ActionId}/decision", new { answer = "no" });
        Assert.Equal("Koniec.", (await http.GetFromJsonAsync<ChatReply>($"/chat/{reply.ConversationId}"))!.Text);
        Assert.Equal(204, (int)(await http.GetAsync($"/chat/{reply.ConversationId}")).StatusCode);
    }
}
