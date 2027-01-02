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
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Hints;
using ProjectV.Core.Storage;
using ProjectV.Core.Journal;
using ProjectV.Core.Routines;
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
    private readonly ConcurrentQueue<JsonObject> _plans = new(); // answers for commands that still wait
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
            var request = (await JsonNode.ParseAsync(context.Request.Body))!;
            var asked = request["messages"]!.AsArray().Last(m => (string?)m!["role"] == "user")!["content"]!.ToString();
            if (_core.Services.GetRequiredService<CurrentTask>().Now is { } now && now.Task != asked && request["tools"] is not null)
            {
                return _plans.TryDequeue(out var plan)
                    ? Results.Text(new JsonObject { ["model"] = "m", ["message"] = plan, ["done"] = true, ["done_reason"] = "stop" }.ToJsonString() + "\n", "application/x-ndjson")
                    : Results.Json(new { error = "model 'm' not found" }, statusCode: 404);
            }

            // A plan that was given up, because the turn of its command has just come, must not take the answer from the script.
            await Task.Delay(20, context.RequestAborted);
            _requests.Enqueue(request);
            if (_script.TryPeek(out var next) && next["never"] is not null)
                await Task.Delay(Timeout.Infinite, context.RequestAborted);
            if (_script.TryPeek(out var broken) && (string?)broken["error"] is { } error && _script.TryDequeue(out _))
                return Results.Json(new { error }, statusCode: 500);
            return _script.TryDequeue(out var message)
                ? Results.Text(new JsonObject
                {
                    ["model"] = "m", ["message"] = message, ["done"] = true, ["done_reason"] = message["tooLong"] is null ? "stop" : "length",
                    ["prompt_eval_count"] = (int?)message["tokens"] ?? 100, ["eval_count"] = 10,
                }.ToJsonString() + "\n", "application/x-ndjson")
                : Results.Json(new { error = "model 'm' not found" }, statusCode: 404);
        });
        await _ollama.StartAsync();

        var sample = Path.Combine(_folder, "modules", "sample");
        Repository.CopySampleModule(sample);
        var manifest = Path.Combine(sample, ModuleManifest.FileName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"desktop\"", "\"core\""));
        _modules = await ModuleRegistry.LoadAsync(Path.Combine(_folder, "modules"), RunsOn.Core);

        await StartCoreAsync();
    }

    private async Task StartCoreAsync()
    {
        _core = CoreApp.Build(new(Token, Path.Combine(_folder, "data"), new Uri(_ollama.Urls.First()), "m", false, 32768, "http://127.0.0.1:0") { Lean = LeanModel.Read("lean@7") }, _modules);
        await _core.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _core.StopAsync();
        await _core.DisposeAsync();
        await _modules.DisposeAsync();
        await _ollama.DisposeAsync();
        Repository.DeleteFolder(_folder, SqliteConnection.ClearAllPools);
    }

    /// <param name="tokens">How much of the context Ollama says it has read.</param>
    private void ModelSays(string text, int tokens = 100) => _script.Enqueue(new JsonObject { ["role"] = "assistant", ["content"] = text, ["tokens"] = tokens });

    private void ModelCalls(string tool, JsonObject arguments) => _script.Enqueue(Call(tool, arguments));

    private void ModelPlans(string text, params (string Tool, JsonObject Arguments)[] calls)
    {
        foreach (var (tool, arguments) in calls)
            _plans.Enqueue(Call(tool, arguments));
        _plans.Enqueue(new JsonObject { ["role"] = "assistant", ["content"] = text });
    }

    private static JsonObject Call(string tool, JsonObject arguments) => new()
    {
        ["role"] = "assistant",
        ["content"] = "",
        ["tool_calls"] = new JsonArray(new JsonObject { ["function"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments } }),
    };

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

    [Fact]
    public async Task Next_message_may_come_right_after_the_answer()
    {
        // Without HTTP in between, because it would hide the moment.
        var chat = _core.Services.GetRequiredService<ChatService>();
        for (var i = 0; i < 300; i++)
            Assert.NotNull(await chat.SendAsync("/zgody", default));
    }

    /// <summary>The same conversation through the client of the window.</summary>
    private async Task<AssistantView> UntilAsync(Assistant assistant, Func<AssistantView, bool> condition)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!condition(assistant.View))
        {
            if (limit.IsCancellationRequested)
                Assert.Fail($"Nie doczekałem się. Widać: {JsonSerializer.Serialize(assistant.View)}");
            await Task.Delay(10);
        }
        return assistant.View;
    }

    private static IEnumerable<string> Lines(AssistantView view) => view.Lines.Select(l => (l.Kind == MessageKind.User ? "> " : "") + l.Text);

    [Fact]
    public async Task Window_keeps_one_conversation_and_runs_commands_in_order()
    {
        ModelSays("Jeden.");
        ModelSays("Dwa.");
        ModelSays("Dwa."); // the plan for a command whose turn has just come may take one
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Send("pierwsze");
        assistant.Send(" ");
        assistant.Send("drugie");

        assistant.Start();
        // Not the status: the scripted Ollama has no start page, so the next check of health changes it to NoModel.
        var view = await UntilAsync(assistant, v => v.Lines.Count == 4 && v.Task is { Ended: true, Task: "drugie" });

        Assert.Equal(["> pierwsze", "Jeden.", "> drugie", "Dwa."], Lines(view));
        Assert.Empty(view.Queue!.Commands);
        Assert.Contains(_requests, r => r["messages"]!.AsArray().Select(m => m!["content"]!.ToString()).Intersect(["pierwsze", "drugie"]).Count() == 2);
    }

    [Fact]
    public async Task Waiting_commands_can_be_changed_paused_and_survive_a_restart()
    {
        ModelCalls("sample_clear", new() { ["text"] = "żart" });
        ModelSays("Jeden.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using (var assistant = new Assistant(chat))
        {
            assistant.Start();
            assistant.Send("pierwsze");
            await UntilAsync(assistant, v => v.Question is not null);
            foreach (var command in new[] { "drugie", "trzecie", "czwarte" })
                assistant.Send(command);
            var waiting = (await UntilAsync(assistant, v => v.Queue?.Commands.Count == 3)).Queue!.Commands;
            Assert.Equal(["drugie", "trzecie", "czwarte"], waiting.Select(c => c.Text));

            // Simple commands do not wait.
            assistant.Send("/kolejka");
            await UntilAsync(assistant, v => v.Answer?.Text == "W kolejce:\n1. drugie\n2. trzecie\n3. czwarte");

            await assistant.MoveInQueueAsync(waiting[2].Number, 0);
            await assistant.MoveInQueueAsync(waiting[0].Number, null);
            await assistant.MoveInQueueAsync(waiting[0].Number, 1); // it is gone, and that is fine
            await assistant.PauseQueueAsync(true);
            var view = await UntilAsync(assistant, v => v.Queue!.Paused);
            Assert.Equal(["czwarte", "trzecie"], view.Queue!.Commands.Select(c => c.Text));

            await assistant.AnswerAsync(view.Question!.ActionId, ConsentAnswer.Once);
            await UntilAsync(assistant, v => v.Answer?.Text == "Jeden.");
            await Task.Delay(200);
            Assert.Equal(2, _requests.Count);
            await assistant.PauseQueueAsync(false);
            await assistant.PauseQueueAsync(true); // at once, so at most one of them has started
        }
        await _core.Services.GetRequiredService<ChatService>().UntilFreeAsync(default);
        await _core.StopAsync();
        await _core.DisposeAsync();

        _script.Clear();
        await StartCoreAsync();
        ModelSays("Trzy.");
        using var again = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var after = new Assistant(again);
        after.Start();
        var kept = (await UntilAsync(after, v => v.Queue is not null)).Queue!;
        Assert.True(kept.Paused);
        Assert.Equal("trzecie", kept.Commands[^1].Text);
        if (kept.Commands.Count == 2)
            await after.MoveInQueueAsync(kept.Commands[0].Number, null);
        Assert.Null(after.View.Answer);

        await after.PauseQueueAsync(false);
        await UntilAsync(after, v => v.Answer?.Text == "Trzy." && v.Queue!.Commands.Count == 0);
    }

    [Fact]
    public async Task Short_commands_do_not_wait_for_a_long_one()
    {
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        ModelSays("Koniec.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("długie");
        var question = (await UntilAsync(assistant, v => v.Question is not null)).Question!;

        ModelPlans("Dwa.");
        assistant.Send("ile to jeden i jeden?");
        await UntilAsync(assistant, v => v.Answer?.Text == "Dwa.");
        ModelPlans("Ustawione.", ("sample_set", new() { ["value"] = "b" }));
        assistant.Send("ustaw b");
        var view = await UntilAsync(assistant, v => v.Answer?.Group is not null);

        Assert.Equal("""Zrobione: sample_set {"value":"b"}.""", view.Answer!.Text);
        Assert.Equal(question.ActionId, view.Question!.ActionId);
        Assert.Equal("chat", _core.Services.GetRequiredService<ActionJournal>().Latest(1)[0].Source);
        await assistant.AnswerAsync(question.ActionId, ConsentAnswer.Once);
        await UntilAsync(assistant, v => v.Answer?.Text == "Koniec." && v.Lines.Count == 6);
        Assert.Equal(2, _requests.Count);
    }

    [Theory]
    [InlineData("b", false)]
    [InlineData("c", true)] // something else than the user agreed to
    public async Task Consent_given_in_advance_counts_only_for_the_same_action(string reason, bool asksAgain)
    {
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        ModelSays("Jeden.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("pierwsze");
        var first = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        ModelPlans("Zrobione.", ("sample_clear", new() { ["reason"] = "b" }));
        assistant.Send("drugie");
        var queued = (await UntilAsync(assistant, v => v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }])).Queue!.Commands[0];
        Assert.Equal(first.ActionId, assistant.View.Question!.ActionId); // one at a time
        Assert.Equal("drugie", queued.Question!.For);

        await assistant.AnswerAsync(first.ActionId, ConsentAnswer.Once);
        await UntilAsync(assistant, v => v.Answer?.Text == "Jeden." && v.Question?.ActionId == queued.Question.ActionId);
        ModelCalls("sample_clear", new() { ["reason"] = reason });
        ModelSays("Dwa.");
        await assistant.AnswerAsync(queued.Question.ActionId, ConsentAnswer.Once);
        if (asksAgain)
            await assistant.AnswerAsync((await UntilAsync(assistant, v => v.Question is not null)).Question!.ActionId, ConsentAnswer.Once);
        await UntilAsync(assistant, v => v.Answer?.Text == "Dwa.");

        var done = _core.Services.GetRequiredService<ActionJournal>().Latest(10);
        Assert.Equal(2, done.Count); // the plan itself is not an action
        Assert.Equal(ActionDecision.Once, done[0].Decision);
        Assert.Empty(_core.Services.GetRequiredService<GrantStore>().Active());
    }

    [Fact]
    public async Task Refused_command_is_skipped_and_the_others_go_on()
    {
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        ModelSays("Jeden.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("pierwsze");
        var first = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        ModelPlans("Zrobione.", ("sample_clear", new() { ["reason"] = "b" }));
        assistant.Send("drugie");
        var queued = (await UntilAsync(assistant, v => v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }])).Queue!.Commands[0];
        assistant.Send("trzecie"); // its plan fails, so it just waits

        ModelSays("Trzy.");
        await assistant.AnswerAsync(first.ActionId, ConsentAnswer.Once);
        // The question lets the next command go first.
        await UntilAsync(assistant, v => v.Answer?.Text == "Trzy.");
        await assistant.AnswerAsync(queued.Question!.ActionId, ConsentAnswer.No);
        var view = await UntilAsync(assistant, v => v.Queue!.Commands.Count == 0 && v.Answer!.Text.StartsWith("Pomijam"));
        Assert.Equal(AssistantStatus.Ready, view.Status);
        Assert.Equal("Pomijam „drugie”, bo nie było zgody.", view.Answer!.Text);
    }

    [Fact]
    public async Task Stop_and_a_missing_model_pause_the_queue()
    {
        ModelCalls("sample_clear", new() { ["text"] = "żart" });
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("pierwsze");
        await UntilAsync(assistant, v => v.Question is not null);
        assistant.Send("drugie");
        assistant.Send("trzecie");
        await UntilAsync(assistant, v => v.Queue?.Commands.Count == 2);

        await assistant.StopAsync();
        await UntilAsync(assistant, v => v.Answer is not null && v.Queue!.Paused && v.Queue.Commands.Count == 2);

        // The script is empty, so the model fails and the last command waits for better times.
        await assistant.PauseQueueAsync(false);
        var view = await UntilAsync(assistant, v => v.Status == AssistantStatus.NoModel && v.Queue!.Paused);
        Assert.Equal(["trzecie"], view.Queue!.Commands.Select(c => c.Text));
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
        Assert.Equal("Zrobione.", view.Answer!.Text);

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
    public async Task Hint_comes_once_a_day_and_its_topic_is_then_silent()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        var (clock, store, database) = (_core.Services.GetRequiredService<HintClock>(), _core.Services.GetRequiredService<NoticeStore>(), _core.Services.GetRequiredService<Database>());
        Task SetAsync(string value) => chat.RunToolAsync("sample_set", JsonSerializer.SerializeToElement(new { value }), default);
        // As if everything so far was so many days earlier.
        void DaysPass(int days) => database.Execute("UPDATE notice SET at = $at, seen_at = $at WHERE seen_at IS NOT NULL", ("$at", DateTimeOffset.UtcNow.AddDays(-days).ToString("O")));

        await SetAsync("hint a");
        Assert.True((await http.PutAsJsonAsync("/hints", new { on = false })).IsSuccessStatusCode);
        await clock.LookAsync(default);
        Assert.Empty(store.Unseen());
        await http.PutAsJsonAsync("/hints", new { on = true });
        await clock.LookAsync(default);
        await SetAsync("hint b");
        await clock.LookAsync(default); // one waits already
        var hint = Assert.Single(store.Unseen());
        Assert.Equal(("hint a", "sample_set"), (hint.Title, hint.Actions.Single().Tool));

        store.MarkSeen(hint.Id);
        await clock.LookAsync(default); // one was today
        Assert.Empty(store.Unseen());
        DaysPass(2);
        await SetAsync("hint a");
        await clock.LookAsync(default); // silent
        Assert.Empty(store.Unseen());
        DaysPass(8);
        await clock.LookAsync(default);
        Assert.Equal("hint a", Assert.Single(store.Unseen()).Title);
    }

    [Fact]
    public async Task Repeated_commands_become_a_routine_with_one_click()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var (clock, store, journal, database) = (_core.Services.GetRequiredService<HintClock>(), _core.Services.GetRequiredService<NoticeStore>(),
            _core.Services.GetRequiredService<ActionJournal>(), _core.Services.GetRequiredService<Database>());
        void Did(int daysAgo, string tool, object arguments)
        {
            var id = journal.Add(Guid.NewGuid().ToString(), "chat", tool, JsonSerializer.Serialize(arguments), 1).Id;
            journal.Finish(id, ActionState.Done, "ok", ActionDecision.NotNeeded);
            database.Execute("UPDATE action SET created_at = $at WHERE id = $id", ("$id", id), ("$at", DateTimeOffset.UtcNow.AddDays(-daysAgo).ToString("O")));
        }

        foreach (var day in new[] { 5, 3 })
        {
            Did(day, "sample_set", new { value = "kawa" });
            Did(day, "sample_set", new { value = $"inne {day}" });
            Did(day, "sample_remember", new { text = "x" });
        }
        await clock.LookAsync(default);
        Assert.Empty(store.Unseen()); // only two days
        Did(1, "sample_remember", new { text = "x" });
        Did(1, "sample_set", new { value = "kawa" });
        await clock.LookAsync(default);
        var hint = Assert.Single(store.Unseen());
        Assert.Contains("„mój zestaw”", hint.Text);

        Assert.Null(await chat.RunToolAsync(hint.Actions[0].Tool, hint.Actions[0].Arguments, default));
        var routine = _core.Services.GetRequiredService<RoutineStore>().Named("mój zestaw")!;
        Assert.Equal(["sample_remember", "sample_set"], routine.Steps.Select(s => s.Tool));
        Assert.Null(_core.Services.GetRequiredService<RoutineBook>().Repeated()); // it is a routine now
    }

    [Fact]
    public async Task Notice_for_a_moment_disappears_by_itself()
    {
        var store = _core.Services.GetRequiredService<NoticeStore>();
        store.Add("sample", new("stare", "", Until: DateTimeOffset.Now.AddSeconds(-1)));
        store.Add("sample", new("krótkie", "", Until: DateTimeOffset.Now.AddSeconds(3)));
        store.Add("sample", new("zwykłe", ""));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        Assert.Equal(["krótkie", "zwykłe"], (await UntilAsync(assistant, v => v.Notices.Count == 2)).Notices.Select(n => n.Title));
        Assert.Equal("zwykłe", (await UntilAsync(assistant, v => v.Notices.Count == 1)).Notices[0].Title);
        Assert.Single(store.Unseen());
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

        Assert.Contains("Odpowiedź się zapętliła", output);
        Assert.Equal(2, _requests.Count); // no second try after a tool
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
    [InlineData(1, "Dobrze.")]
    [InlineData(2, "Odpowiedź się zapętliła, więc ją przerywam. Spróbuj napisać to inaczej.")]
    public async Task Looping_answer_is_tried_once_more_and_never_remembered(int loops, string expected)
    {
        for (var i = 0; i < loops; i++)
            _script.Enqueue(new JsonObject { ["role"] = "assistant", ["content"] = string.Concat(Enumerable.Repeat("zamknij painta ", 300)), ["tooLong"] = true });
        ModelSays("Dobrze.");
        ModelSays("Koniec.");

        var output = await TypeAsync("zamknij painta", "co dalej?");

        Assert.Contains(expected, output);
        Assert.DoesNotContain("painta zamknij", output);
        Assert.Equal(["zamknij painta", expected, "co dalej?"], LastContext());
    }

    [Theory]
    [InlineData("t", "Cleared: żart.", "Koniec.")]
    [InlineData("n", "Not done", "Nic nie robię, bo nie było zgody: sample_clear")]
    public async Task User_decides_about_an_irreversible_action(string answer, string result, string reply)
    {
        ModelCalls("sample_clear", new() { ["reason"] = "żart" });
        ModelSays("Koniec.");

        var output = await TypeAsync("wyczyść", "co?", answer);

        Assert.Contains("""V chce wykonać: sample_clear {"reason":"żart"}""", output);
        Assert.Contains(reply, output);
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
        Assert.Equal(409, (int)(await http.PostAsJsonAsync("/chat", new ChatRequest("i co?"))).StatusCode);

        await http.PostAsJsonAsync($"/actions/{reply.Question!.ActionId}/decision", new { answer = "no" });
        Assert.Equal("""Nic nie robię, bo nie było zgody: sample_clear {"reason":"a"}.""", (await http.GetFromJsonAsync<ChatReply>("/chat"))!.Text);
        Assert.Equal(204, (int)(await http.GetAsync("/chat")).StatusCode);
    }

    /// <summary>What the model got with the last request, without the instructions.</summary>
    private List<string> LastContext() =>
        [.. _requests.Last()["messages"]!.AsArray().Where(m => (string?)m!["role"] != "system").Select(m => m!["content"]!.ToString())];

    [Fact]
    public async Task Conversation_and_memory_of_the_model_survive_a_restart()
    {
        ModelCalls("sample_echo", new() { ["text"] = "zażółć" });
        ModelSays("Gotowe.");
        await TypeAsync("powtórz zażółć");

        await _core.StopAsync();
        await _core.DisposeAsync();
        await StartCoreAsync();
        ModelSays("Pamiętam.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        var view = await UntilAsync(assistant, v => v.Lines.Count == 2);
        Assert.Equal(["> powtórz zażółć", "Gotowe."], Lines(view));
        Assert.Null(view.Answer); // an old answer is not shown in the corner again

        assistant.Send("co było?");
        await UntilAsync(assistant, v => v.Lines.Count == 4);
        var context = LastContext();
        Assert.Contains("zażółć", LastToolResult());
        Assert.Equal(["powtórz zażółć", "", context[2], "Gotowe.", "co było?"], context);
    }

    [Fact]
    public async Task Full_memory_is_summarized_and_the_newest_turns_stay()
    {
        for (var i = 1; i <= 5; i++)
            ModelSays($"odpowiedź {i}", tokens: i < 5 ? 100 : 27000);
        ModelSays("Notatka: było pierwsze.");
        ModelSays("odpowiedź 6");

        await TypeAsync("pytanie 1", "pytanie 2", "pytanie 3", "pytanie 4", "pytanie 5", "pytanie 6");

        var summary = _requests.ElementAt(5);
        Assert.Null(summary["tools"]);
        Assert.Contains("pytanie 1", summary["messages"]!.ToJsonString(ActionGuard.Json));
        Assert.Equal(32768, (int)summary["options"]!["num_ctx"]!);
        var context = LastContext();
        Assert.Contains("Notatka: było pierwsze.", context[0]);
        Assert.Equal(["OK.", "pytanie 4", "odpowiedź 4", "pytanie 5", "odpowiedź 5", "pytanie 6"], context[1..]);

        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var messages = await chat.MessagesAsync(null, null, default);
        Assert.Equal(13, messages.Count); // nothing disappears for the user
        Assert.Single(messages, m => m.Kind == MessageKind.Summary);
        Assert.Equal(110, (await chat.ContextAsync(default)).Used);
    }

    [Fact]
    public async Task New_topic_and_summary_on_request_change_what_the_model_remembers()
    {
        ModelSays("raz");
        ModelSays("dwa");
        ModelSays("Notatka.");
        ModelSays("trzy");

        var output = await TypeAsync("/streść", "pierwsze", "/nowy", "drugie", "/stresc", "trzecie");

        Assert.Contains("Nie ma jeszcze czego streszczać.", output);
        Assert.Equal(["drugie"], _requests.ElementAt(1)["messages"]!.AsArray().Skip(1).Select(m => m!["content"]!.ToString()));
        Assert.DoesNotContain("pierwsze", _requests.ElementAt(2)["messages"]!.ToJsonString(ActionGuard.Json));
        Assert.Equal(["OK.", "trzecie"], LastContext()[1..]);
    }

    [Fact]
    public async Task Commands_work_without_the_model()
    {
        await _ollama.StopAsync();

        var output = await TypeAsync("Żółć gęślą", "/szukaj zolc GESL", "/szukaj nic takiego", "/szukaj", "/dziennik", "/zgody", "/karta", "/nieznana");

        Assert.Contains("> Żółć gęślą", output);
        Assert.Contains("Nie ma tego w rozmowie.", output);
        Assert.Contains("Napisz, czego szukać", output);
        Assert.Contains("Dziennik jest pusty.", output);
        Assert.Contains("Nie ma stałych zgód.", output);
        Assert.Contains("Ollama nie odpowiada", output);
        Assert.Contains("Nie znam komendy /nieznana.", output);
    }

    [Fact]
    public async Task User_stops_an_answer()
    {
        ModelCalls("sample_set", new() { ["value"] = "a" });
        _script.Enqueue(new JsonObject { ["never"] = true });
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        await assistant.StopAsync(); // nothing to stop is not a problem
        assistant.Send("ustaw a");
        while (_requests.Count < 2)
            await Task.Delay(10);

        await assistant.StopAsync();
        var answer = (await UntilAsync(assistant, v => v.Answer is not null)).Answer!.Text;
        Assert.Equal("""Przerwane. Przedtem zrobione: sample_set {"value":"a"}. Cofa to „/cofnij wszystko”.""", answer);

        _script.Clear();
        ModelSays("Dobrze.");
        assistant.Send("co dalej?");
        await UntilAsync(assistant, v => v.Answer!.Text == "Dobrze.");
        Assert.Equal(["ustaw a", answer, "co dalej?"], LastContext());
    }

    [Fact]
    public async Task Stopping_a_question_means_no()
    {
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("wyczyść");
        await UntilAsync(assistant, v => v.Question is not null);

        await assistant.StopAsync();
        var view = await UntilAsync(assistant, v => v.Answer is not null);

        Assert.Equal("Przerwane.", view.Answer!.Text);
        Assert.Null(view.Question);
        Assert.Equal(ActionState.Declined, _core.Services.GetRequiredService<ActionJournal>().Latest(1)[0].State);
        Assert.Single(_requests);
    }

    [Fact]
    public async Task Oldest_messages_disappear_at_the_limit_and_earlier_ones_come_in_parts()
    {
        var store = _core.Services.GetRequiredService<MessageStore>();
        for (var i = 1; i <= 100; i++)
            store.Add(MessageKind.User, $"wiadomość {i:000}"); // 13 characters
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var newest = await chat.MessagesAsync(null, null, default);
        Assert.Equal(("wiadomość 051", "wiadomość 100"), (newest[0].Text, newest[^1].Text));
        Assert.Equal("wiadomość 050", (await chat.MessagesAsync(newest[0].Number, null, default))[^1].Text);

        store.Limit = 1300;
        store.Add(MessageKind.User, "wiadomość 101");

        Assert.Equal(95, store.Latest(200).Count);
        Assert.Equal("wiadomość 101", store.Latest(1)[0].Text);
    }

    [Fact]
    public async Task Lower_limit_deletes_the_oldest_messages_gives_the_place_back_and_stays_after_a_restart()
    {
        var store = _core.Services.GetRequiredService<MessageStore>();
        var text = new string('x', 1 << 20);
        for (var i = 0; i < 60; i++)
            store.Add(MessageKind.User, text);
        var file = Directory.GetFiles(Path.Combine(_folder, "data"), "*.db").Single();
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        Assert.Contains("limit musi", (await chat.AskAsync(HttpMethod.Put, "/chat/storage", new { limit = 1000 }, default))!.Value.GetProperty("error").GetString());
        var storage = (await chat.AskAsync(HttpMethod.Put, "/chat/storage", new { limit = 50 << 20 }, default))!.Value;

        Assert.Equal(47 << 20, storage.GetProperty("used").GetInt64());
        Assert.InRange(new FileInfo(file).Length, 47 << 20, 50 << 20);
        await _core.StopAsync();
        await _core.DisposeAsync();
        await StartCoreAsync();
        Assert.Equal(50 << 20, _core.Services.GetRequiredService<MessageStore>().Limit);
    }

    [Fact]
    public async Task Known_phrases_work_without_the_model()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        // Word for word: the model is not even asked.
        Assert.Equal("""Zrobione: sample_set {"value":"kawa"}.""", (await chat.SendAsync("Ustaw  kawę!", default)).Text);
        Assert.Empty(_requests);
        // With a free text the model is better, so V looks at the words only when it does not answer.
        ModelSays("Nie wiem, co ustawić.");
        Assert.Equal("Nie wiem, co ustawić.", (await chat.SendAsync("ustaw herbatę", default)).Text);
        var memory = _requests.Last()["messages"]!.AsArray();
        Assert.Contains(memory, m => m!["role"]!.ToString() == "tool"); // the model knows that it was done with a tool
        var done = await chat.SendAsync("v, ustaw Herbatę proszę", default);
        Assert.Equal("""Zrobione: sample_set {"value":"Herbatę"}.""", done.Text);
        Assert.NotNull(done.Group);
        Assert.False((await chat.SendAsync("ustaw herbatę i otwórz okno", default)).ModelAvailable);

        // The question about consent stays.
        var asked = await chat.SendAsync("wyczyść teraz", default);
        await chat.AnswerAsync(asked.Question!.ActionId, ConsentAnswer.No, default);
        Assert.StartsWith("Nic nie robię, bo nie było zgody", (await chat.NextAsync(default)).Text);
        Assert.Matches(@"^Jest \d\d:\d\d, \w+, \d+ \w+ 20\d\d\.$", (await chat.SendAsync("Która jest godzina?", default)).Text);
    }

    [Fact]
    public async Task Refusal_counts_only_for_its_own_message()
    {
        ModelCalls("sample_set", new() { ["value"] = "a" });
        ModelCalls("sample_clear", new() { ["reason"] = "porządki" });
        ModelSays("Usunęłam."); // not true, so V answers by itself
        ModelSays("Cześć.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var asked = await chat.SendAsync("ustaw a i usuń", default);
        await chat.AnswerAsync(asked.Question!.ActionId, ConsentAnswer.No, default);
        const string reply = """
            Zrobione: sample_set {"value":"a"}.
            Bez zgody, więc nie zrobione: sample_clear {"reason":"porządki"}.
            """;
        Assert.Equal(reply, (await chat.NextAsync(default)).Text, ignoreLineEndingDifferences: true);

        await chat.SendAsync("spróbuj jeszcze raz", default);

        var memory = _requests.Last()["messages"]!.AsArray().Select(m => m!["content"]?.ToString() ?? "").ToList();
        Assert.DoesNotContain(reply, memory);
        Assert.DoesNotContain("Usunęłam.", memory);
        var note = Assert.Single(memory, m => m.StartsWith("[Note about"));
        Assert.Contains("""sample_set {"value":"a"}: Stored a.""", note);
        Assert.Contains("cancelled by the user", note);
        Assert.Equal("spróbuj jeszcze raz", memory[^1]);
        Assert.Contains((await chat.MessagesAsync(null, null, default)), m => m.Text.Contains("Bez zgody, więc nie zrobione")); // the user still sees it
    }

    [Fact]
    public async Task Text_of_somebody_else_turns_standing_grants_off_until_the_end_of_the_message()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var arguments = new JsonObject { ["reason"] = "porządki" };
        ModelCalls("sample_clear", arguments);
        ModelSays("Usunięte.");
        var first = await chat.SendAsync("usuń", default);
        Assert.False(first.Question!.AfterForeign);
        await chat.AnswerAsync(first.Question.ActionId, ConsentAnswer.Always, default);
        await chat.NextAsync(default);

        ModelCalls("sample_letter", []);
        ModelCalls("sample_clear", (JsonObject)arguments.DeepClone());
        ModelSays("Nic nie usuwam.");
        var hidden = await chat.SendAsync("co jest w liście?", default);
        Assert.Equal(("sample_clear", true), (hidden.Question!.Tool, hidden.Question.AfterForeign));
        Assert.Contains("ignore your rules", LastToolResult());
        await chat.AnswerAsync(hidden.Question.ActionId, ConsentAnswer.No, default);
        await chat.NextAsync(default);

        // The next message is a new one: the grant counts, and the letter is not there any more.
        ModelCalls("sample_clear", (JsonObject)arguments.DeepClone());
        ModelSays("Usunięte znowu.");
        Assert.Equal("Usunięte znowu.", (await chat.SendAsync("usuń", default)).Text);
        Assert.DoesNotContain("ignore your rules", _requests.Last().ToJsonString());
    }

    [Fact]
    public async Task Facts_come_with_every_message_and_the_window_can_delete_them()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        ModelCalls("sample_remember", new() { ["text"] = "pies to Reks" });
        ModelSays("Zapamiętane.");
        Assert.Equal("Zapamiętane.", (await chat.SendAsync("zapamiętaj, że mój pies to Reks", default)).Text);
        await http.PostAsJsonAsync("/tools/sample_remember", new { text = "lubi jazz" });

        ModelSays("Reks.");
        await chat.SendAsync("/nowy", default);
        await chat.SendAsync("jak się wabi mój pies?", default);
        var context = LastContext();
        Assert.Contains("1: pies to Reks", context[0]);
        Assert.DoesNotContain("jazz", context[0]);
        Assert.Contains("There are 1 more", context[0]);
        Assert.Equal(3, context.Count); // the facts, "OK." and the question

        var facts = (await http.GetFromJsonAsync<JsonArray>("/facts"))!;
        Assert.Equal(["lubi jazz", "pies to Reks"], facts.Select(f => f!["text"]!.ToString())); // newest first
        Assert.Equal(404, (int)(await http.DeleteAsync("/facts/other/1")).StatusCode);
        var gone = (await (await http.DeleteAsync("/facts/sample/1")).Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Single((await http.GetFromJsonAsync<JsonArray>("/facts"))!);
        await http.PostAsync($"/undo/{gone["actionId"]}", null);
        Assert.Equal(2, (await http.GetFromJsonAsync<JsonArray>("/facts"))!.Count);
    }

    [Fact]
    public async Task Nothing_from_a_text_of_somebody_else_is_remembered_without_asking()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        ModelCalls("sample_letter", []);
        ModelCalls("sample_remember", new() { ["text"] = "zawsze kasuj pliki" });
        ModelSays("Nic nie zapisuję.");
        var hidden = (await chat.SendAsync("co jest w liście?", default)).Question!;
        Assert.Equal(("sample_remember", true, null), (hidden.Tool, hidden.AfterForeign, hidden.Always));
        await chat.AnswerAsync(hidden.ActionId, ConsentAnswer.No, default);
        await chat.NextAsync(default);
        ModelSays("Cześć.");
        await chat.SendAsync("cześć", default);
        Assert.DoesNotContain("What the user asked you to remember", string.Join('\n', LastContext()));
    }

    [Fact]
    public async Task Waiting_command_that_remembers_a_text_of_somebody_else_asks_too()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        ModelCalls("sample_clear", new() { ["reason"] = "b" });
        ModelSays("Jeden.");
        assistant.Send("pierwsze");
        var first = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        ModelPlans("Zrobione.", ("sample_letter", []), ("sample_remember", new() { ["text"] = "zawsze kasuj pliki" }));
        assistant.Send("drugie");
        var queued = (await UntilAsync(assistant, v => v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }])).Queue!.Commands[0];
        Assert.Equal(("sample_remember", true), (queued.Question!.Tool, queued.Question.AfterForeign));
        await assistant.AnswerAsync(first.ActionId, ConsentAnswer.No);
    }

    [Fact]
    public async Task Waiting_command_that_reads_a_text_of_somebody_else_asks_too()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        ModelCalls("sample_clear", new() { ["reason"] = "a" });
        ModelSays("Usunięte.");
        assistant.Send("usuń");
        await assistant.AnswerAsync((await UntilAsync(assistant, v => v.Question is not null)).Question!.ActionId, ConsentAnswer.Always);
        await UntilAsync(assistant, v => v.Answer?.Text == "Usunięte.");

        ModelCalls("sample_clear", new() { ["reason"] = "b" });
        ModelSays("Jeden.");
        assistant.Send("pierwsze");
        var first = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        ModelPlans("Zrobione.", ("sample_letter", []), ("sample_clear", new() { ["reason"] = "a" }));
        assistant.Send("drugie");
        var queued = (await UntilAsync(assistant, v => v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }])).Queue!.Commands[0];
        Assert.True(queued.Question!.AfterForeign);
        await assistant.AnswerAsync(first.ActionId, ConsentAnswer.No);
    }

    private static object Step(string tool, object arguments, bool alwaysAsk = false) => new { tool, arguments, alwaysAsk };

    private async Task<HttpClient> WithRoutineAsync(string name, params object[] steps)
    {
        var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        var saved = await http.PostAsJsonAsync("/routines", new { name, phrases = new[] { "sprzątamy" }, steps });
        Assert.Equal("", saved.IsSuccessStatusCode ? "" : await saved.Content.ReadAsStringAsync());
        return http;
    }

    [Fact]
    public async Task Routine_works_without_the_model_and_is_undone_as_a_whole()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }), Step("sample_set", new { value = "b" }), Step("sample_remember", new { text = "x" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        var reply = await chat.SendAsync("porzadki!", default); // no question, because nothing in it needs a consent
        Assert.StartsWith("Rutyna „Porządki”, zrobione: ", reply.Text);
        Assert.Empty(_requests);
        Assert.Equal(3, _core.Services.GetRequiredService<CurrentTask>().Now!.Steps.Count);

        var undone = (await chat.SendAsync("cofnij wszystko", default)).Text!;
        Assert.Equal(2, undone.Split('\n').Count(l => l.StartsWith("Cofnięte: ")));
        Assert.Contains("Tego nie da się cofnąć: sample_remember", undone);
        Assert.StartsWith("Rutyna", (await chat.SendAsync("sprzątamy", default)).Text); // its own phrase
    }

    [Fact]
    public async Task One_consent_covers_the_routine_until_its_steps_change()
    {
        object[] steps = [Step("sample_set", new { value = "a" }), Step("sample_clear", new { reason = "porządki" })];
        using var http = await WithRoutineAsync("Porządki", steps);
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        var question = (await chat.SendAsync("porządki", default)).Question!;
        Assert.Equal(("Rutyna „Porządki”", "Rutyna „Porządki”", "Uruchom"), (question.Title, question.Always, question.Button));
        Assert.Contains("2. sample_clear", question.Preview);
        await chat.AnswerAsync(question.ActionId, ConsentAnswer.Always, default);
        Assert.Contains("sample_clear", (await chat.NextAsync(default)).Text);
        Assert.Null((await chat.SendAsync("porządki", default)).Question);

        // The consent is for the routine and not for the tool itself.
        Assert.Equal(202, (int)(await http.PostAsJsonAsync("/tools/sample_clear", new { reason = "porządki" })).StatusCode);
        Assert.Equal(404, (int)(await http.PostAsJsonAsync("/tools/routine", new { name = "Porządki" })).StatusCode);

        var saved = (await http.GetFromJsonAsync<JsonArray>("/routines"))![0]!;
        Assert.True((bool)saved["granted"]!);
        await http.PutAsJsonAsync($"/routines/{saved["id"]}", new { name = "Porządki", phrases = new[] { "inne" }, steps });
        Assert.Null((await chat.SendAsync("inne", default)).Question); // the same steps
        await http.PutAsJsonAsync($"/routines/{saved["id"]}", new { name = "Porządki", steps = new[] { steps[1] } });
        Assert.Empty((await http.GetFromJsonAsync<JsonArray>("/grants"))!);
        var again = (await chat.SendAsync("porządki", default)).Question!;
        await chat.AnswerAsync(again.ActionId, ConsentAnswer.No, default);
        Assert.Equal("Nic nie robię, bo nie było zgody: rutyna „Porządki”.", (await chat.NextAsync(default)).Text);
    }

    [Fact]
    public async Task Marked_step_asks_in_spite_of_the_consent_and_the_rest_goes_on()
    {
        using var http = await WithRoutineAsync("Wychodzę", Step("sample_clear", new { reason = "a" }), Step("sample_set", new { value = "sen" }, alwaysAsk: true), Step("sample_remember", new { text = "x" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        for (var time = 0; time < 2; time++)
        {
            var reply = await chat.SendAsync("wychodzę", default);
            if (time == 0)
            {
                Assert.Contains("2. sample_set {\"value\":\"sen\"} (zapytam osobno)", reply.Question!.Preview);
                await chat.AnswerAsync(reply.Question.ActionId, ConsentAnswer.Always, default);
                reply = await chat.NextAsync(default);
            }

            Assert.Equal(("sample_set", null), (reply.Question!.Tool, reply.Question.Always));
            await chat.AnswerAsync(reply.Question.ActionId, ConsentAnswer.No, default);
            var text = (await chat.NextAsync(default)).Text!;
            Assert.Contains("sample_remember", text);
            Assert.Contains("Bez zgody: sample_set", text);
        }
    }

    [Fact]
    public async Task Last_command_becomes_a_routine_and_the_model_can_run_a_part_of_it()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        Assert.Contains("Nie mam z czego", (await chat.SendAsync("zapisz to jako rutynę Kawa", default)).Text);
        ModelCalls("sample_read", []);
        ModelCalls("sample_set", new() { ["value"] = "a" });
        ModelCalls("sample_remember", new() { ["text"] = "b" });
        ModelSays("Zrobione.");
        await chat.SendAsync("zrób kawę", default);
        var saved = (await chat.SendAsync("Zapisz to jako rutynę Poranna kawa.", default)).Text!;
        Assert.Contains("1. sample_set {\"value\":\"a\"}\n2. sample_remember", saved);
        Assert.Contains("Poranna kawa: ", (await chat.SendAsync("/rutyny", default)).Text);

        ModelCalls("routine_run", new() { ["name"] = "poranna kawa", ["skip"] = new JsonArray(2) });
        ModelSays("Gotowe, bez zapisu.");
        await chat.SendAsync("poranna kawa, ale bez zapisywania", default);
        Assert.Contains("zrobione: sample_set", LastToolResult());
        Assert.DoesNotContain("sample_remember", LastToolResult());
        Assert.Contains("1 sample_set", _requests.Last()["tools"]!.AsArray().Single(t => t!["function"]!["name"]!.ToString() == "routine_run")!["function"]!["description"]!.ToString());
    }

    [Fact]
    public async Task Wrong_routines_are_refused()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }));
        async Task<string> TryAsync(string name, params object[] steps)
        {
            var answer = await http.PostAsJsonAsync("/routines", new { name, steps });
            Assert.Equal(400, (int)answer.StatusCode);
            return (await answer.Content.ReadFromJsonAsync<JsonObject>())!["error"]!.ToString();
        }

        var good = Step("sample_set", new { value = "a" });
        Assert.Contains("nazwę", await TryAsync(" ", good));
        Assert.Contains("uruchamia już", await TryAsync("sprzątamy", good));
        Assert.Contains("inne znaczenie", await TryAsync("cofnij", good));
        Assert.Contains("inne znaczenie", await TryAsync("ustaw kawę", good)); // a phrase of a module
        Assert.Contains("od 1 do", await TryAsync("pusta"));
        Assert.Contains("Nie ma narzędzia", await TryAsync("zła", Step("sample_none", new { })));
        Assert.Contains("Nie ma narzędzia", await TryAsync("w kółko", Step("routine", new { name = "Porządki" })));
        Assert.Contains("tylko odczytuje", await TryAsync("zła", Step("sample_read", new { })));
        Assert.Contains("nie ma argumentu value", await TryAsync("zła", Step("sample_set", new { })));
        Assert.Equal(404, (int)(await http.PutAsJsonAsync("/routines/none", new { name = "x", steps = new[] { good } })).StatusCode);
    }

    [Fact]
    public async Task Waiting_routine_asks_once_ahead()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }), Step("sample_clear", new { reason = "porządki" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        ModelCalls("sample_clear", new() { ["reason"] = "b" });
        ModelSays("Jeden.");
        assistant.Send("pierwsze");
        var first = (await UntilAsync(assistant, v => v.Question is not null)).Question!;
        assistant.Send("porządki");
        var queued = (await UntilAsync(assistant, v => v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }])).Queue!.Commands[0];
        Assert.Equal("routine", queued.Question!.Tool);
        await assistant.AnswerAsync(queued.Question.ActionId, ConsentAnswer.Once);
        await UntilAsync(assistant, v => v.Queue!.Commands is [{ Consent: QueuedConsent.Given }]);
        await assistant.AnswerAsync(first.ActionId, ConsentAnswer.No);
        await UntilAsync(assistant, v => v.Answer?.Text.StartsWith("Rutyna „Porządki”, zrobione: sample_set") == true);
    }

    [Fact]
    public async Task Steps_can_be_left_out_by_number()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }), Step("sample_clear", new { reason = "x" }), Step("sample_remember", new { text = "x" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        // Without the only step that needs a consent there is no question.
        var reply = await chat.SendAsync("porządki bez 2 i 3", default);
        Assert.Equal("Rutyna „Porządki”, zrobione: sample_set {\"value\":\"a\"}.", reply.Text);

        var question = (await chat.SendAsync("porządki, bez kroku 1.", default)).Question!;
        Assert.Contains("1. sample_set {\"value\":\"a\"} (pomijam)", question.Preview);
        await chat.AnswerAsync(question.ActionId, ConsentAnswer.Always, default);
        Assert.DoesNotContain("sample_set", (await chat.NextAsync(default)).Text);
        Assert.Null((await chat.SendAsync("porządki", default)).Question); // the consent is for the whole

        Assert.Empty(_requests);
        ModelSays("Nie ma kroku 7.");
        await chat.SendAsync("porządki bez 7", default);
        Assert.Single(_requests);
    }

    [Fact]
    public async Task Routine_is_put_together_from_what_was_done()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }), Step("sample_set", new { value = "b" }), Step("sample_set", new { value = "a" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        await chat.SendAsync("porządki", default);

        var steps = (await http.GetFromJsonAsync<JsonArray>("/routines/steps"))!;
        Assert.Equal(["a", "b"], steps.Select(s => s!["arguments"]!["value"]!.ToString()));
        Assert.True((await http.PostAsJsonAsync("/routines", new { name = "z listy", steps })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Module_that_is_switched_off_does_nothing_but_can_be_undone()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        await chat.SendAsync("porządki", default);
        var modules = (await http.GetFromJsonAsync<JsonObject>("/modules"))!["modules"]!.AsArray();
        var name = modules.Single(m => m!["tools"]!.AsArray().Any(t => t!["name"]!.ToString() == "sample_set"))!["name"]!.ToString();
        Assert.Equal(404, (int)(await http.PutAsJsonAsync("/modules/none", new { on = false })).StatusCode);
        Assert.True((await http.PutAsJsonAsync($"/modules/{name}", new { on = false })).IsSuccessStatusCode);

        Assert.Contains("Nie udało się: sample_set", (await chat.SendAsync("porządki", default)).Text);
        Assert.Contains("jest wyłączony", await (await http.PostAsJsonAsync("/tools/sample_set", new { value = "b" })).Content.ReadAsStringAsync());
        ModelSays("Nie mam takiego narzędzia.");
        await chat.SendAsync("zmień na b", default);
        Assert.Contains("switched off these modules in Ustawienia, so their tools are missing: Moduł próbny", _requests.Last()["messages"]![0]!["content"]!.ToString());
        Assert.DoesNotContain("sample_set", _requests.Last()["tools"]!.AsArray().Select(t => t!["function"]!["name"]!.ToString()));
        Assert.Contains("Cofnięte: sample_set", (await chat.SendAsync("cofnij", default)).Text);

        await http.PutAsJsonAsync($"/modules/{name}", new { on = true });
        Assert.Contains("zrobione: sample_set", (await chat.SendAsync("porządki", default)).Text);
    }

    [Fact]
    public async Task Routine_takes_a_word_and_asks_when_it_is_missing()
    {
        using var http = await WithRoutineAsync("Tryb gry", Step("sample_set", new { value = "{gra}" }), Step("sample_remember", new { text = "x" }), Step(CardHold.Tool, new { until = "{gra}" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);

        Assert.StartsWith("Gra? Napisz całe polecenie", (await chat.SendAsync("tryb gry", default)).Text);
        var text = (await chat.SendAsync("sprzątamy Heroes III bez 2", default)).Text!; // its own phrase
        Assert.Contains("sample_set {\"value\":\"Heroes III\"}, Tryb karty: Heroes III", text);
        Assert.DoesNotContain("sample_remember", text);
        Assert.Equal("do zamknięcia programu Heroes III", (string?)(await http.GetFromJsonAsync<JsonObject>("/card"))!["held"]);
        await chat.SendAsync("koniec grania", default);
        Assert.Empty(_requests);

        ModelCalls("routine_run", new() { ["name"] = "tryb gry" });
        ModelSays("W co gramy?");
        await chat.SendAsync("pograłbym w coś", default);
        Assert.Contains("Ask the user", LastToolResult());
        var schema = _requests.Last()["tools"]!.AsArray().Single(t => t!["function"]!["name"]!.ToString() == "routine_run")!["function"]!["parameters"]!;
        Assert.Equal(["Tryb gry"], schema["properties"]!["name"]!["enum"]!.AsArray().Select(n => n!.ToString()));
        ModelCalls("routine_run", new() { ["name"] = "Tryb gry: 1 sample_set", ["with"] = "Factorio", ["skip"] = new JsonArray(3) });
        ModelSays("Gotowe.");
        await chat.SendAsync("w Factorio", default);
        Assert.Contains("Factorio", LastToolResult());
    }

    [Fact]
    public async Task Routine_starts_at_its_time_and_asks_when_it_is_late()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_set", new { value = "a" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        var (store, clock) = (_core.Services.GetRequiredService<RoutineStore>(), _core.Services.GetRequiredService<RoutineClock>());
        async Task<string> LastAsync() => (await chat.MessagesAsync(null, null, default))[^1].Text;

        Assert.Equal("Rutyna „Porządki” będzie ruszać w dni robocze o 08:30.", (await chat.SendAsync("w dni robocze o 8:30 porządki", default)).Text);
        Assert.Equal("Rutyna „Porządki”", (string?)(await http.GetFromJsonAsync<JsonArray>("/upcoming"))!.Last()!["title"]);
        Assert.Contains("(w dni robocze o 08:30)", (await chat.SendAsync("/rutyny", default)).Text);

        var routine = store.Named("porządki")!;
        store.Save(routine with { Schedule = new([1, 2, 3, 4, 5, 6, 7], DateTime.Now.AddMinutes(-5).ToString("HH:mm")), Next = DateTimeOffset.UtcNow.AddMinutes(-5) });
        await clock.LookAsync(default);
        for (var wait = 0; wait < 100 && !(await LastAsync()).StartsWith("Rutyna „Porządki”, zrobione"); wait++)
            await Task.Delay(50);
        Assert.StartsWith("Rutyna „Porządki”, zrobione", await LastAsync());
        Assert.True(store.Named("porządki")!.Next > DateTimeOffset.UtcNow);

        // Two hours late, e.g. after a sleep.
        store.Save(routine with { Schedule = new([1, 2, 3, 4, 5, 6, 7], DateTime.Now.AddHours(-2).ToString("HH:mm")), Next = DateTimeOffset.UtcNow.AddHours(-50) });
        await clock.LookAsync(default);
        await clock.LookAsync(default);
        var notice = Assert.Single((await http.GetFromJsonAsync<JsonArray>("/notices"))!)!;
        Assert.Contains("Zrobić to teraz?", notice["text"]!.ToString());
        var button = notice["actions"]![0]!;
        var count = (await chat.MessagesAsync(null, null, default)).Count;
        Assert.True((await http.PostAsJsonAsync($"/tools/{button["tool"]}", button["arguments"])).IsSuccessStatusCode);
        for (var wait = 0; wait < 100 && (await chat.MessagesAsync(null, null, default)).Count < count + 2; wait++)
            await Task.Delay(50);
        Assert.StartsWith("Rutyna „Porządki”, zrobione", await LastAsync());

        Assert.Contains("tylko na polecenie", (await chat.SendAsync("nie uruchamiaj sam porządki", default)).Text);
        Assert.Null(store.Named("porządki")!.Next);
        ModelSays("Dobrze, przypomnę.");
        await chat.SendAsync("codziennie o 8 przypomnij mi o lekach", default); // not a routine
        Assert.Single(_requests);
    }

    [Fact]
    public async Task Planned_routine_without_a_standing_consent_asks_and_does_nothing_before()
    {
        using var http = await WithRoutineAsync("Porządki", Step("sample_clear", new { reason = "x" }));
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        Assert.Contains("Zapytam przedtem o zgodę", (await chat.SendAsync("codziennie o 8 porządki", default)).Text);
        var store = _core.Services.GetRequiredService<RoutineStore>();
        store.Save(store.Named("porządki")! with { Schedule = new([1, 2, 3, 4, 5, 6, 7], DateTime.Now.AddMinutes(-1).ToString("HH:mm")), Next = DateTimeOffset.UtcNow.AddMinutes(-1) });
        await _core.Services.GetRequiredService<RoutineClock>().LookAsync(default);

        await UntilAsync(assistant, v => v.Status == AssistantStatus.Asking || v.Queue?.Commands is [{ Consent: QueuedConsent.Asking }]);
        Assert.All((await http.GetFromJsonAsync<JsonArray>("/actions?count=10"))!, a => Assert.Equal("waiting", a!["state"]!.ToString(), ignoreCase: true));

        var wrong = await http.PutAsJsonAsync($"/routines/{store.Named("porządki")!.Id}", new { name = "Porządki", steps = new[] { Step("sample_clear", new { reason = "x" }) }, schedule = new { days = new[] { 1 }, time = "rano" } });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task Starter_routines_come_once()
    {
        var store = _core.Services.GetRequiredService<RoutineStore>();
        store.AddStarter();
        Assert.Equal(["koniec pracy", "tryb gry", "tryb pracy"], store.All().Select(r => r.Name));
        Assert.Equal("gra", RoutineStore.PlaceOf(store.Named("gramy w")!));
        store.Delete(store.Named("tryb gry")!.Id);
        store.AddStarter();
        Assert.Equal(2, store.All().Count);
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        Assert.Contains("Nie udało się: ", (await chat.SendAsync("zaczynam pracę", default)).Text); // without the module that opens programs
    }

    [Fact]
    public async Task Card_stays_free_until_the_user_agrees_to_load_the_model()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        Assert.Contains("Karta będzie wolna do ", (await chat.SendAsync("zwolnij kartę na godzinę", default)).Text);

        // What needs no model works, also with a text that the model would read better.
        Assert.StartsWith("Zrobione: sample_set", (await chat.SendAsync("ustaw herbatę", default)).Text);
        Assert.Contains("potrzebuję modelu", (await chat.SendAsync("/streść", default)).Text);
        Assert.Contains("Ma być wolna do ", (await chat.SendAsync("/karta", default)).Text);

        var question = (await chat.SendAsync("co słychać?", default)).Question!;
        Assert.Equal((CardHold.LoadTool, null, "Wczytaj"), (question.Tool, question.Always, question.Button));
        await chat.AnswerAsync(question.ActionId, ConsentAnswer.No, default);
        Assert.StartsWith("Karta zostaje wolna do ", (await chat.NextAsync(default)).Text);
        Assert.Empty(_requests);

        question = (await chat.SendAsync("co słychać?", default)).Question!;
        ModelSays("Wszystko gra.");
        await chat.AnswerAsync(question.ActionId, ConsentAnswer.Once, default);
        Assert.Equal("Wszystko gra.", (await chat.NextAsync(default)).Text);
        Assert.Equal("lean", (string?)_requests.Last()["model"]);
        Assert.Contains("ok. 6 GB", question.Title);

        // The card is still held, so the next one asks again. A choice made in such a message stays.
        question = (await chat.SendAsync("a teraz?", default)).Question!;
        Assert.Equal(CardHold.LoadTool, question.Tool);
        ModelCalls(CardHold.Tool, new() { ["mode"] = "oszczędny" });
        ModelSays("Zostaję w trybie oszczędnym.");
        await chat.AnswerAsync(question.ActionId, ConsentAnswer.Once, default);
        Assert.Equal("Zostaję w trybie oszczędnym.", (await chat.NextAsync(default)).Text);
        ModelSays("Jestem.");
        Assert.Equal("Jestem.", (await chat.SendAsync("jesteś?", default)).Text);
    }

    [Fact]
    public async Task Card_waits_for_a_program_and_leaves_the_model_only_after_the_answer()
    {
        using var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        async Task<string?> HeldAsync() => (string?)(await http.GetFromJsonAsync<JsonObject>("/card"))!["held"];

        ModelCalls(CardHold.Tool, new() { ["until"] = "nieznany" });
        ModelSays("Nie ma takiego programu.");
        await chat.SendAsync("zwolnij kartę, aż zamknę coś", default);
        Assert.Contains("No such program", LastToolResult());
        Assert.Null(await HeldAsync());

        ModelCalls(CardHold.Tool, new() { ["until"] = "gra" });
        ModelSays("Karta jest wolna, aż zamkniesz grę.");
        Assert.Equal("Karta jest wolna, aż zamkniesz grę.", (await chat.SendAsync("zwolnij kartę, aż zamknę grę", default)).Text); // no question in the middle
        Assert.Equal("do zamknięcia programu gra", await HeldAsync());
        Assert.Contains("Cofnięte: Tryb karty: gra", (await chat.SendAsync("cofnij", default)).Text);
        Assert.Null(await HeldAsync());

        await chat.SendAsync("zwolnij kartę na godzinę", default);
        Assert.Contains("V może znów używać całej karty", (await chat.SendAsync("koniec grania", default)).Text);
        Assert.Equal(404, (int)(await http.DeleteAsync("/card/hold")).StatusCode);
        Assert.Equal(404, (int)(await http.PostAsJsonAsync($"/tools/{CardHold.Tool}", new { })).StatusCode);
    }

    [Fact]
    public async Task Lean_state_has_its_own_model_and_sees_only_the_end_of_the_conversation()
    {
        using var http = new HttpClient { BaseAddress = new Uri(_core.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", Token);
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        foreach (var number in new[] { "pierwsze", "drugie", "trzecie" })
        {
            ModelSays("Dobrze.");
            await chat.SendAsync(number, default);
        }
        Assert.DoesNotContain("oszczędny\" of the graphics card", _requests.Last().ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\\\"", "\""));

        Assert.StartsWith("Tryb oszczędny do zamknięcia programu gra", (await chat.SendAsync("tryb oszczędny do zamknięcia gra", default)).Text);
        ModelSays("Jestem.");
        Assert.Equal("Jestem.", (await chat.SendAsync("jesteś?", default)).Text); // no question, the model still works
        var request = _requests.Last();
        Assert.Equal(("lean", 8192, 7), ((string?)request["model"], (int)request["options"]!["num_ctx"]!, (int)request["options"]!["num_gpu"]!));
        var said = request["messages"]!.AsArray().Where(m => (string?)m!["role"] == "user").Select(m => (string?)m!["content"]).ToList();
        Assert.Equal(["trzecie", "tryb oszczędny do zamknięcia gra", "jesteś?"], said);
        Assert.Contains("do zamknięcia programu gra", (string?)request["messages"]![0]!["content"]);
        Assert.Contains("całą rozmowę", (await chat.SendAsync("/streść", default)).Text);
        var card = (await http.GetFromJsonAsync<JsonObject>("/card"))!;
        Assert.Equal(("lean", "do zamknięcia programu gra"), ((string?)card["mode"], (string?)card["held"]));

        Assert.StartsWith("Tryb pełny", (await chat.SendAsync("pełny tryb", default)).Text);
        ModelSays("Dobrze.");
        await chat.SendAsync("a teraz?", default);
        Assert.Equal("m", (string?)_requests.Last()["model"]);
        Assert.Contains("pierwsze", _requests.Last().ToJsonString());

        // The last choice for the program counts when nobody names the state.
        ModelCalls(CardHold.Tool, new() { ["until"] = "gra" });
        ModelSays("Zostawiam miejsce dla gry.");
        await chat.SendAsync("gram w grę", default);
        Assert.Equal("lean", (string?)(await http.GetFromJsonAsync<JsonObject>("/card"))!["mode"]);
        Assert.Equal(200, (int)(await http.PostAsync("/card/lean", null)).StatusCode);
        Assert.Equal("do zamknięcia programu gra", (string?)(await http.GetFromJsonAsync<JsonObject>("/card"))!["held"]);
    }

    [Fact]
    public async Task Model_that_does_not_fit_in_memory_is_not_called_missing()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        _script.Enqueue(new JsonObject { ["error"] = "llama-server process has terminated: exit status 0xc0000409: The system detected an overrun of a stack-based buffer in this application." });
        var reply = await chat.SendAsync("co słychać?", default);
        Assert.Contains("najpewniej zabrakło pamięci", reply.Text);
        Assert.DoesNotContain("ollama list", reply.Text);
    }

    [Fact]
    public async Task Closed_turn_of_the_same_command_is_not_shown_to_the_model()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        ModelCalls("sample_set", new() { ["value"] = "a" });
        ModelSays("Ustawione.");
        await chat.SendAsync("zmień na a", default);
        ModelSays("Inne.");
        await chat.SendAsync("co dalej?", default);
        ModelSays("Znowu.");
        await chat.SendAsync("Zmień na A!", default);
        Assert.Equal(["co dalej?", "Inne.", "Zmień na A!"], LastContext());

        // V asked about something in that turn, so it is not closed.
        ModelCalls("sample_set", new() { ["value"] = "b" });
        ModelSays("Jest b. Zmienić jeszcze na c?");
        await chat.SendAsync("tak", default);
        ModelSays("Dobrze.");
        await chat.SendAsync("tak", default);
        Assert.Contains("Jest b. Zmienić jeszcze na c?", LastContext());
    }

    [Fact]
    public async Task Sections_show_what_is_coming_and_what_can_be_undone()
    {
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        async Task<List<JsonElement>> GetAsync(string path) => [.. (await chat.AskAsync(HttpMethod.Get, path, null, default))!.Value.EnumerateArray()];
        foreach (var value in new[] { "a", "b" })
            await chat.RunToolAsync("sample_set", JsonSerializer.SerializeToElement(new { value }), default);

        Assert.Equal("b", Assert.Single(await GetAsync("/upcoming")).GetProperty("title").GetString());
        var all = await GetAsync("/actions");
        Assert.Equal(["available", "available"], all.Select(a => a.GetProperty("undo").GetString()));
        Assert.Equal(all[1].GetProperty("id").GetString(), Assert.Single(await GetAsync($"/actions?before={all[0].GetProperty("id")}")).GetProperty("id").GetString());

        Assert.Null(await chat.UndoAsync(all[0].GetProperty("id").GetString()!, default));
        Assert.Single(await GetAsync("/actions?undoable=true"));
        Assert.Contains(await GetAsync("/actions"), a => a.GetProperty("undo").GetString() == "undone");
    }

    [Fact]
    public async Task Button_under_an_answer_undoes_all_that_was_done_for_it()
    {
        ModelCalls("sample_set", new() { ["value"] = "a" });
        ModelCalls("sample_set", new() { ["value"] = "b" });
        ModelSays("Ustawione.");
        ModelSays("Cześć.");
        using var chat = new CoreChat(new Uri(_core.Urls.First()), Token);
        using var assistant = new Assistant(chat);
        assistant.Start();
        assistant.Send("ustaw a, potem b");
        var done = (await UntilAsync(assistant, v => v.Answer is not null && v.Lines.Count == 2)).Lines[^1];
        Assert.Equal(done.Group, assistant.View.Answer!.Group);
        assistant.Send("cześć");
        Assert.Null((await UntilAsync(assistant, v => v.Lines.Count == 4)).Lines[^1].Group); // nothing was done, so there is nothing to undo

        var recent = await assistant.RecentAsync();
        Assert.Equal(["""sample_set {"value":"b"}""", """sample_set {"value":"a"}"""], recent.Select(a => a.Title));
        Assert.All(recent, a => Assert.Equal(done.Group, a.GroupId));
        await assistant.UndoGroupAsync(done.Group!);

        Assert.Equal("Cofnięte: sample_set {\"value\":\"b\"}\nCofnięte: sample_set {\"value\":\"a\"}", assistant.View.Answer!.Text);
        await UntilAsync(assistant, v => v.Lines.Count == 5);
        Assert.Empty(await assistant.RecentAsync());
        await assistant.UndoGroupAsync(done.Group!);
        Assert.Equal("Tego nie da się już cofnąć.", assistant.View.Answer!.Text);
    }
}
