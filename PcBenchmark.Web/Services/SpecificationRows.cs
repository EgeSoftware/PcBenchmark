using PcBenchmark.Core.Models;

namespace PcBenchmark.Web.Services;

public sealed record SpecificationRow(string ResourceKey, string? Value);
public static class SpecificationRows
{
    public static IReadOnlyList<SpecificationRow> For(Hardware? h, HardwareKind kind) => kind switch
    {
        HardwareKind.Cpu => [new("Cores", Format(h?.Cpu?.Cores)), new("Threads", Format(h?.Cpu?.Threads)),
            new("BaseClock", Format(h?.Cpu?.BaseClockGhz, "GHz")), new("BoostClock", Format(h?.Cpu?.BoostClockGhz, "GHz")),
            new("Socket", h?.Cpu?.Socket), new("Power", Format(h?.Cpu?.PowerWatts, "W"))],
        HardwareKind.Gpu => [new("Vram", Format(h?.Gpu?.VramGb, "GB")), new("MemoryBus", Format(h?.Gpu?.MemoryBusBits, "bit")),
            new("MemoryType", h?.Gpu?.MemoryType), new("Power", Format(h?.Gpu?.PowerWatts, "W"))],
        _ => []
    };
    private static string? Format<T>(T? value, string? unit = null) where T : struct => value is null ? null :
        string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.###}{1}", value.Value, unit is null ? "" : " " + unit);
}
