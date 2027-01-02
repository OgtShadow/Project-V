using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Storage;
using ProjectV.ModuleHost;

namespace ProjectV.Tests;

public sealed class ActionGuardTests : IDisposable
{
    /// <summary>Scripted tools. By default every tool succeeds.</summary>
    private sealed class FakeTools : IToolSource
    {
        public Dictionary<string, ToolManifest> Manifest { get; } = new()
        {
            ["t_read"] = new(0),
            ["t_move"] = new(1, "t_back"),
            ["t_back"] = new(2),
            ["t_delete"] = new(2),
            ["t_clean"] = new(2, Scope: ["folder"]),
            ["t_apply"] = new(2, Preview: "t_read"),
            ["u_open"] = new(1, "t_back"),
        };

        public HashSet<(string, string)> Allowed { get; } = [("t_move", "u_open"), ("u_open", "t_move"), ("t_move", "t_delete")];
        public bool MayUse(string tool, string other) => Allowed.Contains((tool, other));

        public List<string> Calls { get; } = [];
        public Func<string, CallToolResult> Answer { get; set; } = tool => Result("ok", tool == "t_move" ? "back" : null);

        public ToolManifest? Find(string tool) => Manifest.GetValueOrDefault(tool);

        public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken = default)
        {
            Calls.Add(tool);
            return Task.FromResult(Answer(tool));
        }
    }

    private sealed class FakeUser : IApprover
    {
        public Queue<Answer> Answers { get; } = [];
        public int Questions { get; private set; }
        public string? Preview { get; private set; }

        public async Task<Answer> AskAsync(ActionEntry action, CancellationToken cancellationToken)
        {
            Questions++;
            Preview = action.Preview;
            if (Answers.Count == 0)
                await Task.Delay(Timeout.Infinite, cancellationToken);
            return Answers.Dequeue();
        }
    }

    private static CallToolResult Result(string text, string? undo = null, bool error = false) => new()
    {
        Content = [new TextContentBlock { Text = text }],
        IsError = error,
        Meta = undo is null ? null : new JsonObject { [ToolManifest.UndoMetadataKey] = new JsonObject { ["to"] = undo } },
    };

    private readonly string _folder = Directory.CreateTempSubdirectory("projectv-db-").FullName;
    private readonly FakeTools _tools = new();
    private readonly FakeUser _user = new();
    private ActionJournal _journal = null!;
    private UndoJournal _undo = null!;
    private GrantStore _grants = null!;
    private ActionGuard _guard = null!;

    public ActionGuardTests() => Restart();

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Repository.DeleteFolder(_folder);
    }

    /// <summary>A new core on the same database file.</summary>
    private void Restart(IToolSource? tools = null)
    {
        var database = new Database(Path.Combine(_folder, "data", "v.db"));
        (_journal, _undo, _grants) = (new(database, TimeProvider.System), new(database), new(database, TimeProvider.System));
        _journal.CloseInterrupted();
        _undo.ReopenInterrupted();
        _guard = new(tools ?? _tools, _user, _grants, _journal, _undo, TimeSpan.FromMilliseconds(200));
    }

    private Task<ActionOutcome> RunAsync(string tool, string? group = null, params (string Name, object? Value)[] arguments) =>
        _guard.RunAsync(new(tool, arguments.ToDictionary(a => a.Name, a => a.Value), "test", group));

    [Theory]
    [InlineData("t_read")]
    [InlineData("t_move")]
    public async Task Low_risk_runs_without_a_question_and_is_logged(string tool)
    {
        var outcome = await RunAsync(tool, null, ("name", "ż"));

        var entry = Assert.Single(_journal.Latest(10));
        Assert.Equal((outcome.ActionId, tool, """{"name":"ż"}"""), (entry.Id, entry.Tool, entry.Arguments));
        Assert.Equal((ActionState.Done, ActionDecision.NotNeeded, "ok"), (entry.State, entry.Decision, entry.Result));
        Assert.NotNull(entry.FinishedAt);
        Assert.Equal(0, _user.Questions);
    }

    [Fact]
    public async Task Consent_for_once_is_asked_again()
    {
        _user.Answers.Enqueue(Answer.Once);
        _user.Answers.Enqueue(Answer.No);

        Assert.Equal(ActionState.Done, (await RunAsync("t_delete")).State);
        Assert.Equal(ActionState.Declined, (await RunAsync("t_delete")).State);

        Assert.Single(_tools.Calls);
        Assert.Equal([ActionDecision.Declined, ActionDecision.Once], _journal.Latest(2).Select(e => e.Decision!.Value));
    }

    [Fact]
    public async Task Some_actions_ask_each_time_also_in_a_routine()
    {
        _tools.Manifest["t_delete"] = new(2, AlwaysAsk: true);
        _user.Answers.Enqueue(Answer.Always);
        _user.Answers.Enqueue(Answer.Once);

        Assert.Equal(ActionState.Done, (await RunAsync("t_delete")).State);
        Assert.Empty(_grants.Active());
        Assert.Equal(ActionState.Done, (await _guard.RunAsync(new("t_delete", new Dictionary<string, object?>(), "test", InRoutine: true))).State);
        Assert.Equal(2, _user.Questions);
    }

    [Fact]
    public async Task User_sees_what_exactly_will_be_done()
    {
        _tools.Answer = tool => Result(tool == "t_read" ? "3 pliki" : "ok");
        _user.Answers.Enqueue(Answer.Once);

        Assert.Equal(ActionState.Done, (await RunAsync("t_apply", null, ("plan", 1))).State);

        Assert.Equal("3 pliki", _user.Preview);
        Assert.Equal(["t_read", "t_apply"], _tools.Calls);
    }

    [Theory]
    [InlineData("same", true)]
    [InlineData("other", false)] // one file more, and the text shows only the first three
    public async Task Consent_in_advance_counts_for_the_same_plan_with_another_number(string later, bool covered)
    {
        _tools.Manifest["t_apply"] = new(2, Scope: ["folder"], Preview: "t_read");
        CallToolResult Shown(string plan)
        {
            var result = Result("3 pliki");
            result.Meta = new JsonObject { [ToolManifest.FingerprintMetadataKey] = plan };
            return result;
        }

        Dictionary<string, object?> Plan(int number) => new() { ["plan"] = number, ["folder"] = "Pobrane" };
        _tools.Answer = _ => Shown("same");
        _user.Answers.Enqueue(Answer.Once);
        var (allowed, approval) = await _guard.AskAheadAsync(new("t_apply", Plan(1), "queue"), _ => { });
        Assert.True(allowed);
        Assert.Empty(_journal.Latest(10));
        Assert.DoesNotContain("t_apply", _tools.Calls);

        _tools.Answer = _ => Shown(later);
        List<Approval> approvals = [approval!];
        var outcome = await _guard.RunAsync(new("t_apply", Plan(2), "chat", null, approvals));
        Assert.Equal(covered ? ActionState.Done : ActionState.Declined, outcome.State);
        Assert.Equal(covered ? 1 : 2, _user.Questions);

        // Used once.
        Assert.Equal(ActionState.Declined, (await _guard.RunAsync(new("t_apply", Plan(3), "chat", null, covered ? approvals : []))).State);
    }

    [Fact]
    public async Task Action_that_cannot_be_shown_is_not_asked_about()
    {
        _tools.Answer = _ => Result("No such plan.", error: true);

        var outcome = await RunAsync("t_apply");

        Assert.Equal((ActionState.Failed, "No such plan."), (outcome.State, outcome.Text));
        Assert.Equal(0, _user.Questions);
        Assert.Equal(["t_read"], _tools.Calls);
    }

    [Fact]
    public async Task No_answer_means_no()
    {
        var outcome = await RunAsync("t_delete");

        Assert.Equal(ActionState.Declined, outcome.State);
        Assert.Empty(_tools.Calls);
        Assert.Equal(ActionDecision.Expired, _journal.Find(outcome.ActionId)!.Decision);
    }

    [Fact]
    public async Task Standing_grant_survives_a_restart_and_can_be_revoked()
    {
        _user.Answers.Enqueue(Answer.Always);
        await RunAsync("t_delete", null, ("a", 1), ("b", "x"));
        Restart();

        await RunAsync("t_delete", null, ("b", "x"), ("a", 1));
        Assert.Equal(1, _user.Questions);
        Assert.Equal(ActionDecision.StandingGrant, _journal.Latest(1)[0].Decision);

        Assert.True(_grants.Revoke(Assert.Single(_grants.Active()).Id));
        Assert.Equal(ActionState.Declined, (await RunAsync("t_delete", null, ("a", 1), ("b", "x"))).State);
        Assert.Equal(2, _user.Questions);
    }

    [Theory]
    [InlineData("t_delete", "plan", 1, 2, 2)] // no scope: another argument is another task
    [InlineData("t_clean", "plan", 1, 2, 1, "A")] // the scope is the folder, so the plan number may differ
    [InlineData("t_clean", "folder", "A", "B", 2)]
    [InlineData("t_clean", "other", "A", "B", 2)] // the folder is missing
    public async Task Standing_grant_covers_only_its_scope(string tool, string argument, object first, object second, int questions, string? folder = null)
    {
        _user.Answers.Enqueue(Answer.Always);
        _user.Answers.Enqueue(Answer.No);

        foreach (var value in new[] { first, second })
            await RunAsync(tool, null, folder is null ? [(argument, value)] : [(argument, value), ("folder", folder)]);

        Assert.Equal(questions, _user.Questions);
    }

    [Fact]
    public async Task Unknown_tool_and_failures_are_logged()
    {
        await RunAsync("missing");
        _tools.Answer = _ => throw new ModuleException("nie działa");
        await RunAsync("t_read");
        _tools.Answer = _ => Result("błąd", error: true);
        await RunAsync("t_read");

        var entries = _journal.Latest(10);
        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Equal(ActionState.Failed, e.State));
    }

    [Fact]
    public async Task Undo_reverses_the_newest_reversible_action_and_is_logged()
    {
        var first = await RunAsync("t_move");
        var second = await RunAsync("t_move");
        await RunAsync("t_read");

        Assert.Equal(ActionState.Done, (await _guard.UndoLastAsync())!.State);

        Assert.Equal(UndoState.Undone, _undo.Find(second.ActionId)!.State);
        Assert.Equal(first.ActionId, Assert.Single(_undo.Available()).ActionId);
        var entry = _journal.Latest(1)[0];
        Assert.Equal(("t_back", "undo", """{"to":"back"}"""), (entry.Tool, entry.Source, entry.Arguments));
        Assert.Equal(0, _user.Questions);

        Assert.Null(await _guard.UndoAsync(second.ActionId));
        Assert.NotNull(await _guard.UndoLastAsync());
        Assert.Null(await _guard.UndoLastAsync());
    }

    [Fact]
    public async Task Group_is_undone_from_its_last_step()
    {
        var a = await RunAsync("t_move", "praca");
        var other = await RunAsync("t_move");
        var b = await RunAsync("t_move", "praca");
        Assert.Equal([b.ActionId, a.ActionId], _undo.Available("praca").Select(e => e.ActionId));

        Assert.Equal(2, (await _guard.UndoGroupAsync("praca")).Count);

        Assert.Equal(other.ActionId, Assert.Single(_undo.Available()).ActionId);
    }

    [Theory]
    [InlineData(true, UndoState.Stale)]
    [InlineData(false, UndoState.Available)]
    public async Task Refused_undo_is_closed_but_an_unreachable_module_can_be_tried_again(bool refused, UndoState expected)
    {
        var action = await RunAsync("t_move");
        _tools.Answer = _ => refused ? Result("zmienione", error: true) : throw new ModuleException("nie działa");

        Assert.Equal(ActionState.Failed, (await _guard.UndoLastAsync())!.State);

        Assert.Equal(expected, _undo.Find(action.ActionId)!.State);
    }

    [Fact]
    public async Task Tool_that_failed_halfway_can_be_undone()
    {
        _tools.Answer = _ => Result("połowa", "back", error: true);

        Assert.Equal(ActionState.Failed, (await RunAsync("t_move")).State);

        Assert.Single(_undo.Available());
    }

    private static CallToolResult Needs(string tool)
    {
        var result = Result("zamknięte", error: true);
        result.Meta = new JsonObject { [NeededTool.MetadataKey] = new JsonObject { ["tool"] = tool, ["arguments"] = new JsonObject { ["name"] = "x" } } };
        return result;
    }

    [Fact]
    public async Task Tool_gets_what_it_needs_first_and_runs_again()
    {
        var open = false;
        _tools.Answer = tool =>
        {
            if (tool == "u_open")
                open = true;
            return tool == "t_move" && !open ? Needs("u_open") : Result("ok", "back");
        };

        var outcome = await RunAsync("t_move", "praca");

        Assert.Equal((ActionState.Done, "ok"), (outcome.State, outcome.Text));
        Assert.Equal(["t_move", "u_open", "t_move"], _tools.Calls);
        Assert.Equal(2, _journal.Latest(10).Count);
        Assert.Equal("""{"name":"x"}""", _journal.Latest(10).Single(e => e.Tool == "u_open").Arguments);
        // The program is closed last.
        Assert.Equal(outcome.ActionId, _undo.Available("praca")[0].ActionId);
        Assert.Equal(2, _undo.Available("praca").Count);
    }

    [Theory]
    [InlineData("t_read")] // not named in "uses"
    [InlineData("t_delete")] // the user would have to agree
    [InlineData("missing")]
    public async Task Tool_cannot_ask_for_everything(string needed)
    {
        _tools.Answer = _ => Needs(needed);

        Assert.Equal((ActionState.Failed, "zamknięte"), (await RunAsync("t_move")) is var o ? (o.State, o.Text) : default);

        Assert.Equal(["t_move"], _tools.Calls);
    }

    [Fact]
    public async Task Tools_that_need_each_other_stop_at_once_and_say_both_reasons()
    {
        _tools.Answer = tool => tool == "t_move" ? Needs("u_open") : Needs("t_move");

        var outcome = await RunAsync("t_move");

        Assert.Equal((ActionState.Failed, "zamknięte\nzamknięte"), (outcome.State, outcome.Text));
        Assert.Equal(["t_move", "u_open"], _tools.Calls);
    }

    [Fact]
    public void Entries_interrupted_by_a_stop_are_closed_at_startup()
    {
        var waiting = _journal.Add("g", "test", "t_delete", "{}", 2);
        var running = _journal.Add("g", "test", "t_move", "{}", 1);
        _journal.Start(running.Id, ActionDecision.NotNeeded);
        _undo.Add(running.Id, "g", "t_back", "{}");
        _undo.TryMove(running.Id, UndoState.Available, UndoState.Running);

        Restart();

        Assert.Equal(ActionState.Declined, _journal.Find(waiting.Id)!.State);
        Assert.Equal(ActionState.Failed, _journal.Find(running.Id)!.State);
        Assert.Single(_undo.Available());
    }

    [Fact]
    public async Task Undo_works_with_a_real_module_after_a_restart()
    {
        var module = Path.Combine(_folder, "modules", "sample");
        Repository.CopySampleModule(module);
        // Its limit of 2 seconds is for another test, and the first call on a busy computer takes longer.
        var manifest = Path.Combine(module, ModuleManifest.FileName);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"timeoutSeconds\": 2", "\"timeoutSeconds\": 30"));

        await using (var registry = await ModuleRegistry.LoadAsync(Path.GetDirectoryName(module)!, RunsOn.Desktop))
        {
            Restart(registry);
            Assert.Equal(ActionState.Done, (await RunAsync("sample_set", null, ("value", "jeden"))).State);
            Assert.Equal(ActionState.Done, (await RunAsync("sample_set", null, ("value", "dwa"))).State);
        }

        await using (var registry = await ModuleRegistry.LoadAsync(Path.GetDirectoryName(module)!, RunsOn.Desktop))
        {
            Restart(registry);
            Assert.Equal(ActionState.Done, (await _guard.UndoLastAsync())!.State);
            Assert.Equal("jeden", (await RunAsync("sample_read")).Text);

            File.WriteAllText(Path.Combine(module, "value.txt"), "ręczna zmiana");
            Assert.Equal(ActionState.Failed, (await _guard.UndoLastAsync())!.State);
            Assert.Equal("ręczna zmiana", (await RunAsync("sample_read")).Text);
        }
    }
}
