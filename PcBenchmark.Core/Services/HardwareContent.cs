using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public static class HardwareContent
{
    public static bool HasIndexableContent(Hardware h) => h.Benchmarks.Count > 0 ||
        (h.Kind == HardwareKind.Cpu && h.Cpu is { } c &&
            (c.Cores is not null || c.Threads is not null || c.BaseClockGhz is not null || c.BoostClockGhz is not null || c.PowerWatts is not null || !string.IsNullOrWhiteSpace(c.Socket))) ||
        (h.Kind == HardwareKind.Gpu && h.Gpu is { } g &&
            (g.VramGb is not null || g.MemoryBusBits is not null || g.PowerWatts is not null || !string.IsNullOrWhiteSpace(g.MemoryType)));
}
