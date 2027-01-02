using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectV.Modules.System;

public sealed record Disk(string Name, long FreeBytes, long TotalBytes);

public sealed record Memory(long UsedBytes, long TotalBytes);

/// <param name="ProcessorPercent">Of the whole processor, not of one core.</param>
public sealed record RunningProgram(string Name, double ProcessorPercent, long MemoryBytes);

public interface IComputer
{
    IReadOnlyList<Disk> GetDisks();
    Memory GetMemory();

    /// <summary>One line for each card: name, memory used and total in MiB, load in %, temperature in C. Null without an NVIDIA card.</summary>
    Task<string?> ReadGpuAsync(CancellationToken cancellationToken);

    /// <summary>All processes of one program together.</summary>
    Task<IReadOnlyList<RunningProgram>> GetProgramsAsync(CancellationToken cancellationToken);

    bool Lock();

    /// <returns>False when Windows refused.</returns>
    bool Change(Power power);
}

/// <summary>Needs no administrator rights.</summary>
public sealed class Computer : IComputer
{
    public IReadOnlyList<Disk> GetDisks() =>
        [.. DriveInfo.GetDrives()
            .Where(d => d is { DriveType: DriveType.Fixed, IsReady: true })
            .Select(d => new Disk(d.Name, d.AvailableFreeSpace, d.TotalSize))];

    public Memory GetMemory()
    {
        // .NET measures the memory of the whole computer during a collection.
        GC.Collect();
        var info = GC.GetGCMemoryInfo();
        return new Memory(info.MemoryLoadBytes, info.TotalAvailableMemoryBytes);
    }

    public async Task<string?> ReadGpuAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("nvidia-smi")
            {
                ArgumentList = { "--query-gpu=name,memory.used,memory.total,utilization.gpu,temperature.gpu", "--format=csv,noheader,nounits" },
                RedirectStandardInput = true, // the input of the module carries MCP
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            })!;
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode == 0 ? output : null;
        }
        catch (global::System.ComponentModel.Win32Exception)
        {
            return null; // nvidia-smi comes with the driver
        }
    }

    public async Task<IReadOnlyList<RunningProgram>> GetProgramsAsync(CancellationToken cancellationToken)
    {
        var before = Read().ToDictionary(p => p.Id, p => p.Worked);
        var watch = Stopwatch.StartNew();
        await Task.Delay(1000, cancellationToken);
        var after = Read();
        var whole = watch.Elapsed * Environment.ProcessorCount;
        return [.. after.GroupBy(p => p.Name).Select(g => new RunningProgram(g.Key,
            g.Sum(p => before.TryGetValue(p.Id, out var start) && p.Worked > start ? (p.Worked - start) / whole * 100 : 0), g.Sum(p => p.Memory)))];
    }

    private static List<(int Id, string Name, TimeSpan Worked, long Memory)> Read()
    {
        var read = new List<(int, string, TimeSpan, long)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    // Docker and WSL take a lot, and nobody knows them by this name.
                    var name = process.ProcessName is "vmmemWSL" or "vmmem" ? "Docker/WSL" : process.ProcessName;
                    // The private part, because what processes share would be counted many times.
                    read.Add((process.Id, name, WorkedOf(process), process.PrivateMemorySize64));
                }
                catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // It has just ended.
                }
            }
        }
        return read;
    }

    private static TimeSpan WorkedOf(Process process)
    {
        try
        {
            return process.TotalProcessorTime;
        }
        catch (Exception ex) when (ex is global::System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return TimeSpan.Zero; // it belongs to Windows, and an ordinary account sees only its memory
        }
    }

    public bool Lock() => OperatingSystem.IsWindows() && LockWorkStation();

    public bool Change(Power power)
    {
        if (!OperatingSystem.IsWindows())
            return false;
        if (power == Power.Sleep)
            return RtlAdjustPrivilege(ShutdownPrivilege, enable: true, onlyThread: false, out _) == 0 && SetSuspendState(hibernate: false, force: false, wakeupEventsDisabled: false);

        // With any other time than 0 Windows closes the programs by force, and unsaved work is lost.
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"))
        {
            ArgumentList = { power == Power.Off ? "/s" : "/r", "/t", "0" },
            RedirectStandardInput = true, // the input of the module carries MCP
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        })!;
        return process.WaitForExit(TimeSpan.FromSeconds(10)) && process.ExitCode == 0;
    }

    [DllImport("user32.dll")]
    private static extern bool LockWorkStation();

    // Every account has this privilege, but Windows keeps it switched off until a program asks.
    private const int ShutdownPrivilege = 19;

    // BOOLEAN has one byte, unlike BOOL.
    [DllImport("powrprof.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool SetSuspendState(
        [MarshalAs(UnmanagedType.U1)] bool hibernate, [MarshalAs(UnmanagedType.U1)] bool force, [MarshalAs(UnmanagedType.U1)] bool wakeupEventsDisabled);

    [DllImport("ntdll.dll")]
    private static extern int RtlAdjustPrivilege(
        int privilege, [MarshalAs(UnmanagedType.U1)] bool enable, [MarshalAs(UnmanagedType.U1)] bool onlyThread, [MarshalAs(UnmanagedType.U1)] out bool before);
}
