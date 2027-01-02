using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.System;

[McpServerToolType]
public sealed class SystemTools(IComputer computer, PowerClock power)
{
    [McpServerTool(Name = "system_disks"), Description("Tells how much free space the disks of this computer have.")]
    public CallToolResult Disks()
    {
        var disks = computer.GetDisks();
        // A tenth of a big disk is still a lot.
        var full = disks.Where(d => d.FreeBytes < Math.Min(d.TotalBytes / 10, 30L << 30)).Select(d => new Hint($"disk {d.Name}", "Mało miejsca na dysku",
            $"Na dysku {d.Name.TrimEnd('\\')} zostało {Gigabytes(d.FreeBytes).Replace('.', ',')} GB z {Gigabytes(d.TotalBytes).Replace('.', ',')} GB."));
        return disks.Count == 0 ? ToolResult.Error("No disk could be read.")
            : ToolResult.WithHints(string.Join("\n", disks.Select(d => $"{d.Name} free {Gigabytes(d.FreeBytes)} of {Gigabytes(d.TotalBytes)} GB")), full);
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

    [McpServerTool(Name = "system_load"), Description("Tells which programs use the most processor and RAM now. Use it when the computer is slow or loud.")]
    public async Task<CallToolResult> Load(CancellationToken cancellationToken)
    {
        var programs = await computer.GetProgramsAsync(cancellationToken);
        if (programs.Count == 0)
            return ToolResult.Error("The programs could not be read.");
        var busy = programs.OrderByDescending(p => p.ProcessorPercent).Take(5).Where(p => p.ProcessorPercent >= 1).Select(p => $"{p.Name} {p.ProcessorPercent.ToString("0", CultureInfo.InvariantCulture)}%").ToList();
        var big = programs.OrderByDescending(p => p.MemoryBytes).Take(5).Select(p => $"{p.Name} {Gigabytes(p.MemoryBytes)} GB");
        return ToolResult.Success($"Processor: {(busy.Count == 0 ? "nothing uses it much" : string.Join(", ", busy))}\nRAM: {string.Join(", ", big)}");
    }

    [McpServerTool(Name = "system_lock"), Description("Locks the screen. Programs keep working.")]
    public CallToolResult Lock() => computer.Lock() ? ToolResult.Success("The screen is locked.") : ToolResult.Error("Windows did not lock the screen.");

    [McpServerTool(Name = "system_sleep"), Description("Puts the computer to sleep. Programs stay open.")]
    public CallToolResult Sleep()
    {
        power.Set(Power.Sleep, 0);
        return ToolResult.Undoable("The computer goes to sleep in a few seconds.", new { });
    }

    [McpServerTool(Name = "system_shutdown"), Description("Turns the computer off, never a single program. The user has at least a minute to change their mind.")]
    public CallToolResult Shutdown([Description("In how many minutes. Only when the user says it.")] int? minutes = null) => TurnOff(Power.Off, minutes);

    [McpServerTool(Name = "system_restart"), Description("Restarts the computer, never a single program. The user has at least a minute to change their mind.")]
    public CallToolResult Restart([Description("In how many minutes. Only when the user says it.")] int? minutes = null) => TurnOff(Power.Restart, minutes);

    [McpServerTool(Name = "system_keep_on"), Description("Calls off the shutdown, restart or sleep that V has planned.")]
    public CallToolResult KeepOn() =>
        // Also a success when nothing was planned, because the user gets what they want.
        ToolResult.Success(power.Cancel() ? "The plan is called off. The computer stays on." : "Nothing was planned, so the computer stays on.");

    private CallToolResult TurnOff(Power what, int? minutes)
    {
        if (minutes is < 1 or > 24 * 60)
            return ToolResult.Error("The number of minutes must be from 1 to 1440.");
        power.Set(what, minutes ?? 1);
        return ToolResult.Undoable($"The computer {(what == Power.Off ? "turns off" : "restarts")} in {minutes ?? 1} min. The user can still call it off.", new { });
    }

    /// <summary>In the units that Windows shows.</summary>
    private static string Gigabytes(long bytes) => (bytes / (1024.0 * 1024 * 1024)).ToString("0.#", CultureInfo.InvariantCulture);
}
