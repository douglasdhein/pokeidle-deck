using PokeIdleDeck.Services;

namespace PokeIdleDeck.Tests;

public sealed class PerformanceSamplerTests
{
    [Fact]
    public void FirstSampleIncludesHostOnceAndReadsPhysicalMemory()
    {
        var sampler = new PerformanceSampler();
        var state = sampler.Sample([Environment.ProcessId, Environment.ProcessId, 0, -1, int.MaxValue]);

        Assert.Equal(1, state.ProcessCount);
        Assert.True(state.AppMemoryBytes > 0);
        Assert.True(state.TotalMemoryBytes > 0);
        Assert.True(state.AvailableMemoryBytes >= 0);
        Assert.True(state.AvailableMemoryBytes <= state.TotalMemoryBytes);
        Assert.True(state.Uptime >= TimeSpan.Zero);
        Assert.Null(state.AppCpuPercent);
        Assert.Null(state.SystemCpuPercent);
    }

    [Fact]
    public async Task RepeatedSamplesTrackHostEvenWithoutBrowserProcesses()
    {
        var sampler = new PerformanceSampler();
        var first = sampler.Sample([]);
        await Task.Delay(100);
        var next = sampler.Sample([]);

        Assert.Equal(1, next.ProcessCount);
        Assert.True(next.Uptime > first.Uptime);
        Assert.InRange(Assert.IsType<double>(next.AppCpuPercent), 0, 100);
        if (next.SystemCpuPercent is double cpu)
            Assert.InRange(cpu, 0, 100);
    }

    [Fact]
    public void AppCpuUsesMachineCapacityAndIgnoresExitedNewAndRecycledProcesses()
    {
        var before = new Dictionary<(int, long), long>
        {
            [(1, 100)] = 20,
            [(2, 101)] = 30,
            [(3, 102)] = 4000,
            [(4, 103)] = 50
        };
        var after = new Dictionary<(int, long), long>
        {
            [(1, 100)] = 80,
            [(2, 101)] = 70,
            [(4, 104)] = 10000,
            [(5, 105)] = 30000
        };

        var cpu = PerformanceSampler.CalculateAppCpu(before, after, TimeSpan.FromTicks(100), 4);

        Assert.Equal(25d, cpu);
    }

    [Fact]
    public void AppCpuDistinguishesIdleFromMissingCounters()
    {
        var cpu = new Dictionary<(int, long), long> { [(1, 100)] = 20 };
        var elapsed = TimeSpan.FromSeconds(1);

        Assert.Null(PerformanceSampler.CalculateAppCpu([], cpu, elapsed, 2));
        Assert.Null(PerformanceSampler.CalculateAppCpu(cpu, [], elapsed, 2));
        Assert.Null(PerformanceSampler.CalculateAppCpu(cpu, cpu, TimeSpan.Zero, 2));
        Assert.Null(PerformanceSampler.CalculateAppCpu(cpu, cpu, elapsed, 0));
        Assert.Equal(0d, PerformanceSampler.CalculateAppCpu(cpu, cpu, elapsed, 2));
    }

    [Theory]
    [InlineData(100, 600, 100d)]
    [InlineData(175, 600, 25d)]
    [InlineData(200, 600, 0d)]
    [InlineData(100, 500, null)]
    [InlineData(99, 600, null)]
    [InlineData(201, 600, null)]
    public void SystemCpuSubtractsIdleOnceAndRejectsInvalidCounters(long idle, long total, double? expected)
    {
        Assert.Equal(expected, PerformanceSampler.CalculateSystemCpu((100, 500), (idle, total)));
    }
}
