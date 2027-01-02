using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ProjectV.Contracts;

namespace ProjectV.ModuleSdk;

/// <summary>Entry point of a module: <c>await ModuleApp.RunAsync(args, services => ...);</c></summary>
public static class ModuleApp
{
    /// <summary>Serves all classes marked with [McpServerToolType] in the calling program until the host disconnects.</summary>
    public static Task RunAsync(string[] args, Action<IServiceCollection>? configure = null)
    {
        var manifest = ModuleManifest.Load(Path.Combine(AppContext.BaseDirectory, ModuleManifest.FileName));
        var builder = Host.CreateApplicationBuilder(args);

        // stdout carries the protocol, so logs must go to stderr.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        builder.Services.AddSingleton(manifest);
        builder.Services.AddSingleton(new ModuleData(
            Environment.GetEnvironmentVariable(ModuleManifest.DataVariable) ?? Path.Combine(AppContext.BaseDirectory, "data")));
        builder.Services.AddSingleton<INotices, Notices>();
        configure?.Invoke(builder.Services);
        builder.Services
            .AddMcpServer(o => o.ServerInfo = new() { Name = manifest.Name, Version = manifest.Version })
            .WithStdioServerTransport()
            .WithToolsFromAssembly(Assembly.GetEntryAssembly()!);

        return builder.Build().RunAsync();
    }
}
