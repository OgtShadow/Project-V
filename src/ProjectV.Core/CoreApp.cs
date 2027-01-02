using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using ProjectV.Contracts;
using ProjectV.Core.Api;
using ProjectV.Core.Chat;
using ProjectV.Core.Guard;
using ProjectV.Core.Hints;
using ProjectV.Core.Journal;
using ProjectV.Core.Modules;
using ProjectV.Core.Notices;
using ProjectV.Core.Queue;
using ProjectV.Core.Routines;
using ProjectV.Core.Storage;
using ProjectV.ModuleHost;

namespace ProjectV.Core;

/// <param name="DataFolder">Folder of the database.</param>
/// <param name="Think">Lets the model reason before it answers, which is slower.</param>
/// <param name="Context">How many tokens of the conversation and tool descriptions the model sees. More needs more graphics memory.</param>
/// <param name="GpuLayers">How many layers of the model go to the graphics card. The rest works on the processor, slower. Null leaves it to Ollama.</param>
/// <param name="Url">Address to listen on. Null leaves it to ASP.NET, as in the container.</param>
public sealed record CoreSettings(string Token, string DataFolder, Uri OllamaUrl, string Model, bool Think, int Context, string? Url, int? GpuLayers = null)
{
    /// <summary>Takes less of the graphics card, e.g. during a game.</summary>
    public LeanModel Lean { get; init; } = LeanModel.Read("gemma4:12b@20");

    public static CoreSettings FromEnvironment()
    {
        static string? Get(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
        var inContainer = Get("DOTNET_RUNNING_IN_CONTAINER") == "true";
        return new CoreSettings(
            Get("PROJECTV_TOKEN") ?? "",
            ModuleStartup.DataFolder,
            new Uri(Get("OLLAMA_BASE_URL") ?? "http://localhost:11434"),
            Get("OLLAMA_MODEL") ?? "gemma4:12b",
            Get("OLLAMA_THINK") == "true",
            int.TryParse(Get("OLLAMA_CONTEXT") ?? "32768", out var context) && context > 0
                ? context
                : throw new InvalidOperationException("OLLAMA_CONTEXT must be a whole number above zero, e.g. 32768."),
            inContainer ? null : Get("PROJECTV_CORE_URL") ?? NodeProtocol.DefaultCoreUrl)
        {
            Lean = LeanModel.Read(Get("OLLAMA_LEAN") ?? "gemma4:12b@20"),
        };
    }
}

/// <param name="Size">About how many GB of the card it takes, as measured.</param>
public sealed record LeanModel(string Model, int? GpuLayers, int Context = 8192, int Size = 6)
{
    /// <param name="text">A name, or a name with the number of layers on the card, e.g. gemma4:12b@20.</param>
    public static LeanModel Read(string text) => text.Split('@') switch
    {
        [var model] => new(model, null),
        [var model, var layers] when int.TryParse(layers, out var count) && count >= 0 => new(model, count),
        _ => throw new InvalidOperationException("OLLAMA_LEAN must be a name of a model, or a name with the number of layers, e.g. gemma4:12b@20."),
    };
}

public static class CoreApp
{
    private const long MaxMessage = 4 * 1024 * 1024;

    /// <param name="modules">Modules that run in the core. The caller disposes them.</param>
    public static WebApplication Build(CoreSettings settings, ModuleRegistry modules)
    {
        if (settings.Token.Length < Token.MinimumLength)
            throw new InvalidOperationException($"PROJECTV_TOKEN musi mieć co najmniej {Token.MinimumLength} znaki. Tworzy go scripts/dev.ps1.");

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = MaxMessage);
        if (settings.Url is not null)
            builder.WebHost.UseUrls(settings.Url);

        builder.Services.ConfigureHttpJsonOptions(o =>
            o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
        builder.Services.AddSignalR(o =>
        {
            o.MaximumReceiveMessageSize = MaxMessage;
            o.KeepAliveInterval = TimeSpan.FromSeconds(5);
            o.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
        }).AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

        builder.Services
            .AddSingleton(settings)
            .AddSingleton(_ => modules)
            .AddSingleton(TimeProvider.System)
            .AddSingleton(new Database(Path.Combine(settings.DataFolder, "projectv.db")))
            .AddSingleton<Backup>()
            .AddSingleton<ActionJournal>()
            .AddSingleton<UndoJournal>()
            .AddSingleton<GrantStore>()
            .AddSingleton<NodeRegistry>()
            .AddSingleton<ModuleSwitch>()
            .AddSingleton<RoutineStore>()
            .AddSingleton<RoutineBook>()
            .AddSingleton<CardHold>()
            .AddSingleton<AllTools>()
            .AddHostedService<CardWatch>()
            .AddSingleton<IToolCatalog>(s => s.GetRequiredService<AllTools>())
            .AddSingleton<IToolSource>(s => s.GetRequiredService<IToolCatalog>())
            .AddSingleton<ModuleLists>()
            .AddSingleton<IFactSource>(s => s.GetRequiredService<ModuleLists>())
            .AddSingleton<UserQuestions>()
            .AddSingleton<IApprover>(s => s.GetRequiredService<UserQuestions>())
            .AddSingleton<ActionGuard>()
            .AddSingleton<WaitingActions>()
            .AddSingleton<ModelCheck>()
            .AddSingleton<BasicCommands>()
            .AddSingleton<MessageStore>()
            .AddSingleton<CurrentTask>()
            .AddSingleton<QueueStore>()
            .AddHostedService<QueueWorker>()
            .AddSingleton<QueuePlanner>()
            .AddHostedService(s => s.GetRequiredService<QueuePlanner>())
            .AddSingleton<GraphicsCard>()
            .AddSingleton<ChatService>()
            .AddSingleton<NoticeStore>()
            .AddSingleton<HintClock>()
            .AddHostedService(s => s.GetRequiredService<HintClock>())
            .AddSingleton<RoutineClock>()
            .AddHostedService(s => s.GetRequiredService<RoutineClock>())
            .AddHostedService<NoticeDelivery>();

        var app = builder.Build();
        app.Services.GetRequiredService<ActionJournal>().CloseInterrupted();
        app.Services.GetRequiredService<UndoJournal>().ReopenInterrupted();

        var clients = app.Services.GetRequiredService<IHubContext<ClientHub>>();
        app.Services.GetRequiredService<MessageStore>().Added += message => _ = clients.Clients.All.SendAsync(ClientProtocol.Message, message);
        app.Services.GetRequiredService<CurrentTask>().Changed += task => _ = clients.Clients.All.SendAsync(ClientProtocol.Steps, task);
        app.Services.GetRequiredService<QueueStore>().Changed += queue => _ = clients.Clients.All.SendAsync(ClientProtocol.Queue, queue);
        app.Services.GetRequiredService<QueuePlanner>().Answered += answer => _ = clients.Clients.All.SendAsync(ClientProtocol.Answer, answer);

        app.UseToken(settings.Token);
        app.MapApi();
        app.MapHub<NodeHub>(NodeProtocol.Path);
        app.MapHub<ClientHub>(ClientProtocol.Path);
        return app;
    }
}
