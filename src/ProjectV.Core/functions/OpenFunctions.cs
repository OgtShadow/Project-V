using System.Diagnostics;

namespace ProjectV.functions;

public class OpenFunctions
{
  public static (int ExitCode, string StdErr, string StdOut) OpenSpotify()
  {
    const int timeoutMilliseconds = 5000;

    using var process = new Process();
    process.StartInfo = new ProcessStartInfo
    {
      FileName = "powershell",
      Arguments = "-NoProfile -Command \"$ErrorActionPreference = 'Stop'; try { Start-Process 'spotify:' } catch { Start-Process 'spotify' }\"",
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
      CreateNoWindow = true
    };

    process.Start();

    if (!process.WaitForExit(timeoutMilliseconds))
    {
      process.Kill(entireProcessTree: true);
      throw new TimeoutException($"OpenSpotify timed out after {timeoutMilliseconds} ms.");
    }

    var stdout = process.StandardOutput.ReadToEnd();
    var stderr = process.StandardError.ReadToEnd();

    return (process.ExitCode, stderr, stdout);
  }
}