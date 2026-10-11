using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

// IDs only: names, specifications and visibility are always resolved on the server.
public sealed record PcBuildState
{
    public int Version { get; init; } = 1;
    public int? Cpu { get; init; }
    public int? Gpu { get; init; }
    public int? Motherboard { get; init; }
    public int[] Ram { get; init; } = [];
    public int[] Ssd { get; init; } = [];
    public int[] Hdd { get; init; } = [];
    public int? Psu { get; init; }
    public int? Case { get; init; }
    public int? Cooler { get; init; }
    public bool HasValidShape() => Version == 1 && Ram is { Length: <= 4 } && Ssd is { Length: <= 8 }
        && Hdd is { Length: <= 8 } && AllIds().All(id => id > 0);
    public IEnumerable<int> AllIds() => new[] { Cpu, Gpu, Motherboard, Psu, Case, Cooler }
        .Where(id => id.HasValue).Select(id => id!.Value).Concat(Ram ?? []).Concat(Ssd ?? []).Concat(Hdd ?? []);
}
public sealed record PcBuildItem(string Slot, int Id, string Name, string DetailPath);
public sealed record PcBuildIssue(string Key, string? Slot = null);
public sealed record PcBuildResult(PcBuildState State, IReadOnlyList<PcBuildItem> Items,
    IReadOnlyList<PcBuildIssue> Issues, CompatibilityAssessment Assessment, IReadOnlyList<string> MissingSlots);
public interface IPcBuildService
{
    Task<PcBuildResult> ValidateAsync(PcBuildState state, CancellationToken cancellationToken);
}
public static class PcBuildSlots
{
    public static readonly IReadOnlyDictionary<string, HardwareKind> Supported = new Dictionary<string, HardwareKind>
    { ["cpu"] = HardwareKind.Cpu, ["gpu"] = HardwareKind.Gpu, ["ram"] = HardwareKind.Ram,
      ["ssd"] = HardwareKind.Ssd, ["hdd"] = HardwareKind.Hdd, ["motherboard"] = HardwareKind.Motherboard,
      ["psu"] = HardwareKind.PowerSupply, ["case"] = HardwareKind.Case, ["cooler"] = HardwareKind.CpuCooler };
    public static readonly string[] All = ["cpu", "gpu", "motherboard", "ram", "ssd", "hdd", "psu", "case", "cooler"];
    public static string ShareQuery(PcBuildState state)
    {
        if (!state.HasValidShape())
            throw new ArgumentException("Invalid or unsupported build state.");
        var parts = new List<string> { "v=1" };
        foreach (var (slot, id) in new[] { ("cpu", state.Cpu), ("gpu", state.Gpu), ("motherboard", state.Motherboard),
            ("psu", state.Psu), ("case", state.Case), ("cooler", state.Cooler) })
            if (id.HasValue) parts.Add($"{slot}={id.Value}");
        foreach (var (slot, ids) in new[] { ("ram", state.Ram), ("ssd", state.Ssd), ("hdd", state.Hdd) })
            foreach (var id in ids) parts.Add($"{slot}={id}");
        return string.Join('&', parts);
    }
}
