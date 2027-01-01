using ModelContextProtocol.Protocol;

namespace ProjectV.Modules.System.Tests;

public class SystemToolsTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private sealed class FakeComputer(string? gpu = null, params Disk[] disks) : IComputer
    {
        public IReadOnlyList<Disk> GetDisks() => disks;
        public Memory GetMemory() => new(20 * Gb, 64 * Gb);
        public Task<string?> ReadGpuAsync(CancellationToken cancellationToken) => Task.FromResult(gpu);
    }

    private static string Text(CallToolResult result) => ((TextContentBlock)result.Content[0]).Text;

    [Fact]
    public void Disks_and_memory_are_given_in_gigabytes()
    {
        var tools = new SystemTools(new FakeComputer(null, new Disk(@"C:\", 100 * Gb + Gb / 2, 500 * Gb), new Disk(@"D:\", 0, Gb)));

        Assert.Equal("C:\\ free 100.5 of 500 GB\nD:\\ free 0 of 1 GB", Text(tools.Disks()));
        Assert.Equal("RAM used 20 of 64 GB", Text(tools.Memory()));
    }

    [Fact]
    public async Task Gpu_data_is_described()
    {
        var result = await new SystemTools(new FakeComputer("NVIDIA GeForce RTX, 11661, 16311, 7, 41\r\n")).Gpu(default);
        Assert.Equal("NVIDIA GeForce RTX: memory used 11661 of 16311 MiB, load 7%, temperature 41 C", Text(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no devices")]
    public async Task Missing_gpu_is_reported(string? output) =>
        Assert.True((await new SystemTools(new FakeComputer(output)).Gpu(default)).IsError);

    [Fact]
    public async Task Real_computer_can_be_read()
    {
        var computer = new Computer();

        Assert.All(computer.GetDisks(), d => Assert.InRange(d.FreeBytes, 0, d.TotalBytes));
        var memory = computer.GetMemory();
        Assert.InRange(memory.UsedBytes, 1, memory.TotalBytes);
        await computer.ReadGpuAsync(default); // with or without a card it must not throw
    }
}
