using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public static class HardwareContent
{
    public const string DevelopmentOnlySource = "UserBenchmark";
    public static string DisplayName(Hardware h) => DisplayName(h.Brand.Name, h.Model);
    public static string DisplayName(string brand, string model) => model.StartsWith(brand + " ", StringComparison.OrdinalIgnoreCase)
        ? model : brand + " " + model;
    public static bool HasIndexableContent(Hardware h) => !h.Benchmarks.Any(r => r.Source?.Name == DevelopmentOnlySource) && (h.Benchmarks.Count > 0 ||
        (h.Kind == HardwareKind.Cpu && h.Cpu is { } c &&
            (c.Cores is not null || c.Threads is not null || c.BaseClockGhz is not null || c.BoostClockGhz is not null || c.PowerWatts is not null || !string.IsNullOrWhiteSpace(c.Socket))) ||
        (h.Kind == HardwareKind.Gpu && h.Gpu is { } g &&
            (g.VramGb is not null || g.MemoryBusBits is not null || g.PowerWatts is not null || !string.IsNullOrWhiteSpace(g.MemoryType))) ||
        (h.Kind == HardwareKind.Ram && h.Ram is { } r &&
            (r.CapacityGb != null || r.SpeedMtPerSecond != null || r.ModuleCount != null || !string.IsNullOrWhiteSpace(r.MemoryType))) ||
        (h.Kind == HardwareKind.Ssd && h.Ssd is { } s &&
            (s.CapacityGb != null || s.ReadMegabytesPerSecond != null || s.WriteMegabytesPerSecond != null ||
                !string.IsNullOrWhiteSpace(s.Interface) || !string.IsNullOrWhiteSpace(s.FormFactor))));
}
