using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ProjectV.Contracts;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.System.Tests;

public class SystemToolsTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private sealed class FakeComputer(string? gpu = null, params Disk[] disks) : IComputer
    {
        public IReadOnlyList<Disk> GetDisks() => disks;
        public Memory GetMemory() => new(20 * Gb, 64 * Gb);
        public Task<string?> ReadGpuAsync(CancellationToken cancellationToken) => Task.FromResult(gpu);
        public IReadOnlyList<RunningProgram> Programs { get; init; } = [];
        public Task<IReadOnlyList<RunningProgram>> GetProgramsAsync(CancellationToken cancellationToken) => Task.FromResult(Programs);
        public List<Power> Done { get; } = [];
        public bool Allows { get; init; } = true;
        public bool Lock() => Allows;
        public bool Change(Power power)
        {
            Done.Add(power);
            return Allows;
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 20, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Heard : INotices
    {
        public List<ModuleNotice> All { get; } = [];
        public Task SendAsync(ModuleNotice notice, CancellationToken cancellationToken)
        {
            All.Add(notice);
            return Task.CompletedTask;
        }
    }

    private readonly Clock _clock = new();
    private readonly Heard _heard = new();

    private (SystemTools Tools, PowerClock Power) Make(IComputer computer)
    {
        var power = new PowerClock(computer, _heard, _clock, NullLogger<PowerClock>.Instance);
        return (new(computer, power), power);
    }

    private async Task WaitAsync(PowerClock power, int seconds)
    {
        _clock.Now += TimeSpan.FromSeconds(seconds);
        await power.CheckAsync(default);
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    [Fact]
    public void Disks_and_memory_are_given_in_gigabytes()
    {
        var tools = Make(new FakeComputer(null, new Disk(@"C:\", 100 * Gb + Gb / 2, 500 * Gb), new Disk(@"D:\", 0, Gb))).Tools;

        Assert.Equal("C:\\ free 100.5 of 500 GB\nD:\\ free 0 of 1 GB", Text(tools.Disks()));
        Assert.Equal("RAM used 20 of 64 GB", Text(tools.Memory()));
    }

    [Fact]
    public void Almost_full_disk_gives_a_hint()
    {
        var disks = Make(new FakeComputer(null, new Disk(@"C:\", 12 * Gb + Gb / 2, 930 * Gb), new Disk(@"D:\", 40 * Gb, 2000 * Gb), new Disk(@"E:\", 20 * Gb, 120 * Gb))).Tools.Disks();
        var hint = Assert.Single(disks.Meta![Hint.MetadataKey].Deserialize<List<Hint>>(JsonSerializerOptions.Web)!);
        Assert.Equal("Na dysku C: zostało 12,5 GB z 930 GB.", hint.Text);
    }

    [Fact]
    public async Task Gpu_data_is_described()
    {
        var result = await Make(new FakeComputer("NVIDIA GeForce RTX, 11661, 16311, 7, 41\r\n")).Tools.Gpu(default);
        Assert.Equal("NVIDIA GeForce RTX: memory used 11661 of 16311 MiB, load 7%, temperature 41 C", Text(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no devices")]
    public async Task Missing_gpu_is_reported(string? output) =>
        Assert.True((await Make(new FakeComputer(output)).Tools.Gpu(default)).IsError);

    [Fact]
    public async Task Shutdown_warns_a_minute_before_and_then_happens_once()
    {
        var computer = new FakeComputer();
        var (tools, power) = Make(computer);

        Assert.NotNull(tools.Shutdown(minutes: 30).Meta?[ToolManifest.UndoMetadataKey]);
        await WaitAsync(power, 28 * 60);
        Assert.Empty(_heard.All);
        await WaitAsync(power, 61);
        await WaitAsync(power, 1);
        var notice = Assert.Single(_heard.All);
        Assert.StartsWith("Komputer wyłączy się o 20:30:00.", notice.Text);
        Assert.Equal(("system_keep_on", new DateTimeOffset(2027, 1, 1, 20, 30, 0, TimeSpan.Zero)), (notice.Actions![0].Tool, notice.Until));
        Assert.Empty(computer.Done);

        await WaitAsync(power, 58);
        await WaitAsync(power, 5);
        Assert.Equal([Power.Off], computer.Done);
    }

    [Fact]
    public async Task Shutdown_can_be_called_off()
    {
        var computer = new FakeComputer();
        var (tools, power) = Make(computer);

        Assert.NotNull(tools.Restart().Meta?[ToolManifest.UndoMetadataKey]); // "cofnij" works only with it
        await WaitAsync(power, 30);
        Assert.StartsWith("The plan is called off", Text(tools.KeepOn()));
        await WaitAsync(power, 31);
        Assert.Empty(computer.Done);
        Assert.StartsWith("Nothing was planned", Text(tools.KeepOn()));
    }

    [Fact]
    public async Task Computer_does_not_turn_off_right_after_it_woke_up()
    {
        var computer = new FakeComputer();
        var (tools, power) = Make(computer);

        tools.Shutdown();
        await WaitAsync(power, 3600);
        await WaitAsync(power, 1);
        Assert.Empty(computer.Done);
    }

    [Fact]
    public async Task Sleep_comes_after_the_answer_and_a_refusal_is_told()
    {
        var computer = new FakeComputer { Allows = false };
        var (tools, power) = Make(computer);

        Assert.NotNull(tools.Sleep().Meta?[ToolManifest.UndoMetadataKey]);
        await WaitAsync(power, 2);
        Assert.Empty(computer.Done);
        await WaitAsync(power, 3);
        Assert.Equal([Power.Sleep], computer.Done);
        Assert.Contains("nie pozwolił na uśpienie", Assert.Single(_heard.All).Text);
        Assert.True(tools.Lock().IsError);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void Wrong_number_of_minutes_plans_nothing(int minutes)
    {
        var tools = Make(new FakeComputer()).Tools;
        Assert.True(tools.Shutdown(minutes).IsError);
        Assert.StartsWith("Nothing was planned", Text(tools.KeepOn()));
    }

    [Fact]
    public async Task Programs_are_sorted_by_processor_and_memory()
    {
        var tools = Make(new FakeComputer { Programs = [new("Code", 3, 2 * Gb), new("chrome", 41.6, Gb), new("idle", 0.2, Gb / 2)] }).Tools;
        Assert.Equal("Processor: chrome 42%, Code 3%\nRAM: Code 2 GB, chrome 1 GB, idle 0.5 GB", Text(await tools.Load(default)));
    }

    [Fact]
    public async Task Real_computer_can_be_read()
    {
        var computer = new Computer();

        Assert.All(computer.GetDisks(), d => Assert.InRange(d.FreeBytes, 0, d.TotalBytes));
        var memory = computer.GetMemory();
        Assert.InRange(memory.UsedBytes, 1, memory.TotalBytes);
        await computer.ReadGpuAsync(default); // with or without a card it must not throw
        var programs = await computer.GetProgramsAsync(default);
        // This test itself is among them, and its private part is never more than all it uses.
        using var me = global::System.Diagnostics.Process.GetCurrentProcess();
        Assert.InRange(programs.Single(p => p.Name == me.ProcessName).MemoryBytes, 1, 100 * Gb);
        Assert.InRange(programs.Sum(p => p.ProcessorPercent), 0, 110);
        Assert.InRange(programs.Sum(p => p.MemoryBytes), 1, 2 * computer.GetMemory().TotalBytes);
    }
}
