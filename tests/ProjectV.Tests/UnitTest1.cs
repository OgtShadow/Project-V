using System.Diagnostics;

namespace ProjectV.Tests;

public class UnitTest1
{
    [Fact]
    public void AITest()
    {
        var command = "docker compose exec ollama ollama run llama3.2 \"Odpowiedz tylko jednym slowem: tak\"";
        var result = RunCommand(command, timeoutMilliseconds: 120000);

        Assert.True(result.ExitCode == 0, $"Command failed. StdErr: {result.StdErr}");

        var response = result.StdOut.Trim().ToLowerInvariant();
        Assert.Contains("tak", response);
    }

    private static (int ExitCode, string StdOut, string StdErr) RunCommand(string command, int timeoutMilliseconds)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -Command \"Set-Location '{GetRepositoryRoot()}'; {command}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        process.Start();

        if (!process.WaitForExit(timeoutMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"Command timed out after {timeoutMilliseconds} ms.");
        }

        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();

        return (process.ExitCode, stdout, stderr);
    }

    private static string GetRepositoryRoot()
    {
        var current = Directory.GetCurrentDirectory();
        var directory = new DirectoryInfo(current);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ProjectV.sln")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new DirectoryNotFoundException("Could not locate repository root containing ProjectV.sln.");
        }

        return directory.FullName;
    }
}
