using System.Text.Json;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Journal;
using ProjectV.Core.Modules;
using ProjectV.Core.Notices;
using ProjectV.Core.Queue;
using ProjectV.ModuleHost;

namespace ProjectV.Core.Api;

public sealed record Decision(Answer? Answer);

public static class Endpoints
{
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        app.MapGet(Token.PublicPath, async (NodeRegistry nodes, ModelCheck model) =>
            new { Status = "ok", Model = await model.IsReadyAsync(), Node = nodes.Online });

        app.MapGet("/modules", (ModuleRegistry local, NodeRegistry nodes) => new
        {
            Node = nodes.Info is { } node ? new { node.Name, nodes.Online } : null,
            Modules = local.Modules.Select(m => Describe(m.Manifest, m.Tools, available: true))
                .Concat((nodes.Info?.Modules ?? []).Select(m => Describe(m.Manifest, NodeRegistry.ReadTools(m), nodes.Online))),
            Failures = local.Failures.Select(f => new NodeModuleFailure(f.Module, f.Reason)).Concat(nodes.Info?.Failures ?? []),
        });

        app.MapPost("/tools/{name}", async (string name, Dictionary<string, JsonElement> arguments, IToolSource tools, WaitingActions actions) =>
        {
            var known = tools.Find(name) is not null;
            var outcome = await actions.RunAsync(new(name, arguments.ToDictionary(a => a.Key, a => (object?)a.Value), "api"));
            return Results.Json(outcome, statusCode:
                !known ? StatusCodes.Status404NotFound
                : outcome.State == ActionState.Waiting ? StatusCodes.Status202Accepted
                : StatusCodes.Status200OK);
        });

        app.MapPost("/actions/{id}/decision", async (string id, Decision decision, WaitingActions actions, ActionJournal journal) =>
        {
            if (decision.Answer is not { } answer)
                return Results.BadRequest(new { Error = "answer: once, always albo no" });
            if (journal.Find(id) is null)
                return Results.NotFound();
            return await actions.AnswerAsync(id, answer) is { } outcome
                ? Results.Ok(outcome)
                : Results.Conflict(new { Error = "To działanie nie czeka na odpowiedź." });
        });

        // A reply with a question is 202: answer it with /actions/{id}/decision and then GET /chat for the next reply.
        app.MapPost("/chat", async (ChatRequest request, ChatService chat, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return Results.BadRequest(new { Error = "message nie może być puste" });
            return await chat.SendAsync(request.Message, cancellationToken) is { } reply
                ? Reply(reply)
                : Results.Conflict(new { Error = "V odpowiada jeszcze na poprzednią wiadomość." });
        });
        app.MapGet("/chat", async (ChatService chat, CancellationToken cancellationToken) =>
            await chat.NextAsync(cancellationToken) is { } reply ? Reply(reply) : Results.NoContent());
        app.MapPost("/chat/stop", async (ChatService chat, QueueStore queue) =>
        {
            // First the queue, so that the next command does not start. A stop usually means that something went wrong.
            var paused = queue.PauseWaiting();
            if (await chat.StopAsync())
                return Results.NoContent();
            if (paused)
                queue.SetPaused(false);
            return Results.Conflict(new { Error = "V teraz nic nie robi." });
        });
        app.MapGet("/chat/steps", (CurrentTask task) => task.Now is { } now ? Results.Ok(now) : Results.NoContent());

        // For the windows: the message waits for its turn (202), and its questions and answer come in /chat/steps. Simple commands are answered at once.
        app.MapPost("/queue", async (ChatRequest request, ChatService chat, QueueStore queue) =>
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return Results.BadRequest(new { Error = "message nie może być puste" });
            if (await chat.RunAtOnceAsync(request.Message) is { } answer)
                return Results.Ok(new ChatReply(answer));
            return queue.Add(request.Message.Trim()) is { } added
                ? Results.Accepted("/queue", added)
                : Results.Conflict(new { Error = "W kolejce czeka już za dużo poleceń." });
        });
        app.MapGet("/queue", (QueueStore queue) => queue.View);
        app.MapDelete("/queue/{number:long}", (long number, QueueStore queue) => queue.Remove(number) ? Results.NoContent() : Results.NotFound());
        app.MapPost("/queue/{number:long}/move", (long number, MoveRequest request, QueueStore queue) =>
            queue.Move(number, request.Place) ? Results.NoContent() : Results.NotFound());
        app.MapPost("/queue/pause", (QueueStore queue) => queue.SetPaused(true));
        app.MapPost("/queue/resume", (QueueStore queue) => queue.SetPaused(false));

        app.MapGet("/chat/context", (ChatService chat) => chat.ContextUse);
        app.MapGet("/chat/commands", () => BasicCommands.All);

        // Oldest first. Older ones come with before = the lowest number that the client has.
        app.MapGet("/messages", (MessageStore messages, long? before, int? count, string? search) =>
            messages.Latest(Math.Clamp(count ?? 50, 1, 200), before, search));

        app.MapGet("/actions", (ActionJournal journal, IToolSource tools, int? count) =>
            journal.Latest(Math.Clamp(count ?? 50, 1, 500)).Select(a => new
            {
                a.Id, a.GroupId, a.Source, a.Tool, a.Arguments, Title = ActionText.Title(tools, a.Tool, a.Arguments),
                a.Risk, a.State, a.Decision, a.Result, a.CreatedAt, a.FinishedAt,
            }));
        app.MapGet("/actions/{id}", (string id, ActionJournal journal) => OrNotFound(journal.Find(id)));

        app.MapGet("/undo", (UndoJournal undo, ActionJournal journal, IToolSource tools, int? count) =>
            undo.Available().Take(Math.Clamp(count ?? 50, 1, 500)).Select(e => (Entry: e, Action: journal.Find(e.ActionId)!)).Select(e => new
            {
                e.Entry.ActionId, e.Entry.GroupId, e.Entry.Tool, e.Entry.Arguments, e.Entry.State,
                Title = ActionText.Title(tools, e.Action.Tool, e.Action.Arguments), At = e.Action.CreatedAt,
            }));
        app.MapPost("/undo/groups/{id}", async (string id, ChatService chat) =>
            await chat.UndoAsync(id) is { } text ? Results.Ok(new { Text = text }) : Results.Conflict(new { Error = "Tego nie da się już cofnąć." }));
        app.MapPost("/undo/{id}", async (string id, ActionGuard guard, UndoJournal undo, IHostApplicationLifetime lifetime) =>
        {
            if (undo.Find(id) is null)
                return Results.NotFound();
            return await guard.UndoAsync(id, lifetime.ApplicationStopping) is { } outcome
                ? Results.Ok(outcome)
                : Results.Conflict(new { Error = "Tego działania nie da się już cofnąć." });
        });

        app.MapGet("/notices", (NoticeStore notices) => notices.Unseen());
        app.MapPost("/notices/{id}/seen", (string id, NoticeStore notices) => notices.MarkSeen(id) ? Results.NoContent() : Results.NotFound());

        app.MapGet("/grants", (GrantStore grants, IToolSource tools) =>
            grants.Active().Select(g => new { g.Id, g.Tool, g.Scope, Title = ActionText.Title(tools, g.Tool, g.Scope), g.GrantedAt }));
        app.MapDelete("/grants/{id}", (string id, GrantStore grants) => grants.Revoke(id) ? Results.NoContent() : Results.NotFound());
    }

    private static IResult Reply(ChatReply reply) =>
        Results.Json(reply, statusCode: reply.Question is null ? StatusCodes.Status200OK : StatusCodes.Status202Accepted);

    private static IResult OrNotFound(object? value) => value is null ? Results.NotFound() : Results.Ok(value);

    private static object Describe(ModuleManifest module, IEnumerable<Tool> tools, bool available) => new
    {
        module.Name,
        module.Version,
        module.Description,
        module.RunsOn,
        Available = available,
        Tools = tools.Select(t => new
        {
            t.Name,
            t.Description,
            module.Tools[t.Name].Risk,
            module.Tools[t.Name].Undo,
            module.Tools[t.Name].Scope,
            t.InputSchema,
        }),
    };
}

/// <summary>Tells if Ollama answers. Short, because /health waits for it.</summary>
public sealed class ModelCheck(CoreSettings settings) : IDisposable
{
    private readonly HttpClient _http = new() { BaseAddress = settings.OllamaUrl, Timeout = TimeSpan.FromSeconds(1) };

    public async Task<bool> IsReadyAsync()
    {
        try
        {
            using var response = await _http.GetAsync("/");
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    public void Dispose() => _http.Dispose();
}
