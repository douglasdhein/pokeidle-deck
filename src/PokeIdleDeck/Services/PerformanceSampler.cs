using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PokeIdleDeck.Services;

public sealed record PerformanceSnapshot(
    double? AppCpuPercent,
    double? SystemCpuPercent,
    long AppMemoryBytes,
    long? TotalMemoryBytes,
    long? AvailableMemoryBytes,
    int ProcessCount,
    TimeSpan Uptime);

/// <summary>Call serially on a worker with a fresh snapshot of this deck's WebView2 process IDs.</summary>
public sealed class PerformanceSampler
{
    private const uint QueryLimitedInformation = 0x1000;
    private const ushort AllProcessorGroups = ushort.MaxValue;

    private readonly long _started = Stopwatch.GetTimestamp();
    private readonly TimeSpan _initialUptime;
    private readonly int _processors = GetActiveProcessorCount(AllProcessorGroups);
    private Dictionary<(int Id, long Created), long> _previousCpu = [];
    private (long Idle, long Total)? _previousSystem;
    private long _previousTimestamp;

    public PerformanceSampler()
    {
        using var host = Process.GetCurrentProcess();
        _initialUptime = DateTime.UtcNow - host.StartTime.ToUniversalTime();
    }

    public PerformanceSnapshot Sample(IReadOnlyCollection<int> browserProcessIds)
    {
        var timestamp = Stopwatch.GetTimestamp();
        var ids = new HashSet<int>(browserProcessIds) { Environment.ProcessId };
        var cpu = new Dictionary<(int Id, long Created), long>(ids.Count);
        long workingSet = 0;

        foreach (int id in ids)
        {
            if (id <= 0)
                continue;

            // Query only known PIDs. A renderer may exit between enumeration and either read.
            using var handle = OpenProcess(QueryLimitedInformation, false, id);
            if (handle.IsInvalid ||
                !GetProcessTimes(handle, out long created, out _, out long kernel, out long user) ||
                !K32GetProcessMemoryInfo(handle, out var counters, Marshal.SizeOf<ProcessMemoryCounters>()))
                continue;

            cpu.Add((id, created), kernel + user);
            workingSet += (long)counters.WorkingSet;
        }

        var elapsed = Stopwatch.GetElapsedTime(_previousTimestamp, timestamp);
        var appCpu = CalculateAppCpu(_previousCpu, cpu, elapsed, _processors);
        _previousTimestamp = timestamp;
        _previousCpu = cpu;

        // GetSystemTimes only covers the calling thread's processor group above 64 CPUs.
        (long Idle, long Total)? system = _processors is > 0 and <= 64 &&
            GetSystemTimes(out long idle, out long systemKernel, out long systemUser)
            ? (idle, systemKernel + systemUser)
            : null;
        var systemCpu = CalculateSystemCpu(_previousSystem, system);
        _previousSystem = system;

        var memory = new MemoryStatus { Length = Marshal.SizeOf<MemoryStatus>() };
        bool hasMemory = GlobalMemoryStatusEx(ref memory);
        return new PerformanceSnapshot(
            appCpu, systemCpu, workingSet,
            hasMemory ? memory.TotalPhysical : null,
            hasMemory ? memory.AvailablePhysical : null,
            cpu.Count, _initialUptime + Stopwatch.GetElapsedTime(_started, timestamp));
    }

    internal static double? CalculateAppCpu(
        Dictionary<(int Id, long Created), long> previous,
        Dictionary<(int Id, long Created), long> current,
        TimeSpan elapsed, int processors)
    {
        if (elapsed <= TimeSpan.Zero || processors <= 0)
            return null;

        // Match by PID and creation time so exits, new renderers and PID reuse cannot spike CPU.
        long? busy = null;
        foreach (var (process, ticks) in current)
        {
            if (previous.TryGetValue(process, out long start) && ticks >= start)
                busy = (busy ?? 0) + (ticks - start);
        }

        return busy is long delta
            ? Math.Clamp(100d * delta / elapsed.Ticks / processors, 0, 100)
            : null;
    }

    internal static double? CalculateSystemCpu(
        (long Idle, long Total)? previous, (long Idle, long Total)? current)
    {
        if (previous is not { } before || current is not { } after)
            return null;

        // Windows includes idle time in kernel time. Subtract it exactly once.
        long total = after.Total - before.Total;
        long idle = after.Idle - before.Idle;
        return total > 0 && idle >= 0 && idle <= total
            ? 100d * (total - idle) / total
            : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public int Length, Load;
        public long TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint Size, PageFaults;
        public nuint PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool,
            PeakNonPagedPool, NonPagedPool, PagefileUsage, PeakPagefileUsage;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle process,
        out long creationTime, out long exitTime, out long kernelTime, out long userTime);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool K32GetProcessMemoryInfo(SafeProcessHandle process,
        out ProcessMemoryCounters counters, int size);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int GetActiveProcessorCount(ushort group);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
