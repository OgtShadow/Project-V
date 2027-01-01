using System.Diagnostics;

namespace ProjectV.Modules.System;

public sealed record Disk(string Name, long FreeBytes, long TotalBytes);

public sealed record Memory(long UsedBytes, long TotalBytes);

public interface IComputer
{
    IReadOnlyList<Disk> GetDisks();
    Memory GetMemory();

    /// <summary>One line for each card: name, memory used and total in MiB, load in %, temperature in C. Null without an NVIDIA card.</summary>
    Task<string?> ReadGpuAsync(CancellationToken cancellationToken);
}

/// <summary>Only reads. Needs no administrator rights.</summary>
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
}
