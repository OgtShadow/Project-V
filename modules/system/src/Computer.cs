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

    private static List<(int Id, string Name, TimeSpan Worked, long Memory)> Read() => OperatingSystem.IsWindows() ? ReadWindows() : ReadOther();

    /// <summary>One question about all processes, as the Task Manager asks. The Process class cannot tell what is private in RAM, nor anything about Docker to an ordinary account.</summary>
    private static List<(int Id, string Name, TimeSpan Worked, long Memory)> ReadWindows()
    {
        const int allProcesses = 5, tooSmall = unchecked((int)0xC0000004);
        var size = 1 << 20;
        while (true)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(allProcesses, buffer, size, out var needed);
                if (status == tooSmall)
                {
                    size = Math.Max(needed, size) + (1 << 16); // new ones may start in the meantime
                    continue;
                }
                var read = new List<(int, string, TimeSpan, long)>();
                // SYSTEM_PROCESS_INFORMATION for 64 bits: 0 offset of the next one, 8 private working set, 40 user time, 48 kernel time, 56 name, 80 process id.
                for (var entry = buffer; status == 0; entry += Marshal.ReadInt32(entry))
                {
                    var id = (int)Marshal.ReadInt64(entry, 80);
                    // The process without a name has an empty pointer.
                    var name = Marshal.ReadIntPtr(entry, 64) is var text && text == 0 ? "" : Marshal.PtrToStringUni(text, Marshal.ReadInt16(entry, 56) / 2);
                    // 0 is the time when the processor does nothing. The other is memory of all programs that Windows has squeezed, so nobody can close it.
                    if (id != 0 && name is not ("" or "Memory Compression"))
                    {
                        read.Add((id, NameOf(name), TimeSpan.FromTicks(Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48)), Marshal.ReadInt64(entry, 8)));
                    }
                    if (Marshal.ReadInt32(entry) == 0)
                        break;
                }
                return read;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    /// <summary>Docker and WSL take a lot, and nobody knows them by the name of their process.</summary>
    private static string NameOf(string file) => file is "vmmemWSL" or "vmmem" ? "Docker/WSL" : file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;

    private static List<(int Id, string Name, TimeSpan Worked, long Memory)> ReadOther()
    {
        var read = new List<(int, string, TimeSpan, long)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    read.Add((process.Id, process.ProcessName, process.TotalProcessorTime, process.WorkingSet64));
                }
                catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
                {
                    // It has just ended.
                }
            }
        }
        return read;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int what, nint buffer, int size, out int needed);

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
