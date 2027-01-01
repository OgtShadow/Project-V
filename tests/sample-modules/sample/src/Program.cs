using System.ComponentModel;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args);

[McpServerToolType]
public static class SampleTools
{
    [McpServerTool(Name = "sample_echo"), Description("Returns the given text.")]
    public static string Echo(string text) => text;

    [McpServerTool(Name = "sample_environment"), Description("Tells whether the module sees an environment variable.")]
    public static bool SeesVariable(string name) => Environment.GetEnvironmentVariable(name) is not null;

    [McpServerTool(Name = "sample_wait"), Description("Answers after the given number of seconds.")]
    public static async Task<string> Wait(int seconds, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
        return "done";
    }

    [McpServerTool(Name = "sample_crash"), Description("Ends the module process without an answer.")]
    public static string Crash()
    {
        Environment.Exit(1);
        return "";
    }
}
