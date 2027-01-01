using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.System;

[McpServerToolType]
public sealed class SystemTools(IComputer computer)
{
    [McpServerTool(Name = "system_disks"), Description("Tells how much free space the disks of this computer have.")]
    public CallToolResult Disks()
    {
        var disks = computer.GetDisks().Select(d => $"{d.Name} free {Gigabytes(d.FreeBytes)} of {Gigabytes(d.TotalBytes)} GB").ToList();
        return disks.Count == 0 ? ToolResult.Error("No disk could be read.") : ToolResult.Success(string.Join("\n", disks));
    }

    [McpServerTool(Name = "system_memory"), Description("Tells how much RAM of this computer is used.")]
    public CallToolResult Memory()
    {
        var memory = computer.GetMemory();
        return ToolResult.Success($"RAM used {Gigabytes(memory.UsedBytes)} of {Gigabytes(memory.TotalBytes)} GB");
    }

    [McpServerTool(Name = "system_gpu"), Description("Tells the load, used memory and temperature of the graphics card (GPU). When the user says just \"card\" (karta), they mean this one.")]
    public async Task<CallToolResult> Gpu(CancellationToken cancellationToken)
    {
        if (await computer.ReadGpuAsync(cancellationToken) is not { } output)
            return ToolResult.Error("The graphics card cannot be read. Only NVIDIA cards are supported.");

        var cards = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(',', StringSplitOptions.TrimEntries))
            .Where(values => values.Length == 5)
            .Select(v => $"{v[0]}: memory used {v[1]} of {v[2]} MiB, load {v[3]}%, temperature {v[4]} C")
            .ToList();
        return cards.Count == 0 ? ToolResult.Error("The graphics card gave no data.") : ToolResult.Success(string.Join("\n", cards));
    }

    /// <summary>In the units that Windows shows.</summary>
    private static string Gigabytes(long bytes) => (bytes / (1024.0 * 1024 * 1024)).ToString("0.#", CultureInfo.InvariantCulture);
}
