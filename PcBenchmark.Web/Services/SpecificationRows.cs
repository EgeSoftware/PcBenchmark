using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Web.Services;

public sealed record SpecificationRow(string ResourceKey, string? Value);
public static class SpecificationRows
{
    public static IReadOnlyList<SpecificationRow> For(Hardware? h, HardwareKind kind)
    {
        var rows = Legacy(h, kind).ToList();
        if (kind is not (HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd or HardwareKind.Usb)) return rows;
        var claims = h?.StorageFields.Where(o => o.Verified && o.Source is { ImportAllowed: true, CommercialReuseVerified: true, UpstreamRightsVerified: true, RightsReviewedAt: not null }
            && !string.IsNullOrWhiteSpace(o.Source.PermissionReference) && !string.IsNullOrWhiteSpace(o.VerificationReference)
            && StorageSpecificationMatcher.Validate(new(o.Field, o.Value, o.Unit, o.SourceUrl, o.ObservedAt, true, o.VerificationReference), kind, DateTimeOffset.UtcNow) == null)
            .GroupBy(o => o.Field).ToDictionary(g => g.Key, g => g.Select(o => (o.Value, o.Unit)).Distinct().Count() == 1 ? g.First() : null) ?? [];
        foreach (var field in Enum.GetValues<StorageField>().Where(f => StorageSpecificationMatcher.AllowedField(kind, f) && f != StorageField.ReportedSpeedMhz))
        {
            var key = ResourceKey(field); var index = rows.FindIndex(r => r.ResourceKey == key);
            var claim = claims.GetValueOrDefault(field);
            var value = claim == null ? null : claim.Value + (claim.Unit is null or "count" ? "" : " " + claim.Unit);
            if (index < 0) rows.Add(new(key, value));
            else if (value != null) rows[index] = rows[index].Value == null || rows[index].Value == value ? new(key, value) : new(key, null);
            else if (claims.ContainsKey(field)) rows[index] = new(key, null); // Conflicting evidence is never displayed as a fact.
        }
        return rows;
    }
    private static string ResourceKey(StorageField f) => f switch
    {
        StorageField.CapacityGb => "Capacity", StorageField.SpeedMtPerSecond => "MemorySpeed",
        StorageField.ReadMegabytesPerSecond => "ReadSpeed", StorageField.WriteMegabytesPerSecond => "WriteSpeed",
        _ => f.ToString()
    };
    private static IReadOnlyList<SpecificationRow> Legacy(Hardware? h, HardwareKind kind) => kind switch
    {
        HardwareKind.Cpu => [new("Cores", Format(h?.Cpu?.Cores)), new("Threads", Format(h?.Cpu?.Threads)),
            new("BaseClock", Format(h?.Cpu?.BaseClockGhz, "GHz")), new("BoostClock", Format(h?.Cpu?.BoostClockGhz, "GHz")),
            new("Socket", h?.Cpu?.Socket), new("Power", Format(h?.Cpu?.PowerWatts, "W"))],
        HardwareKind.Gpu => [new("Vram", Format(h?.Gpu?.VramGb, "GB")), new("MemoryBus", Format(h?.Gpu?.MemoryBusBits, "bit")),
            new("MemoryType", h?.Gpu?.MemoryType), new("Power", Format(h?.Gpu?.PowerWatts, "W"))],
        HardwareKind.Ram => [new("Capacity", Format(h?.Ram?.CapacityGb, "GB")), new("MemoryType", h?.Ram?.MemoryType),
            new("MemorySpeed", Format(h?.Ram?.SpeedMtPerSecond, "MT/s")), new("ModuleCount", Format(h?.Ram?.ModuleCount))],
        HardwareKind.Ssd => [new("Capacity", Format(h?.Ssd?.CapacityGb, "GB")), new("Interface", h?.Ssd?.Interface),
            new("FormFactor", h?.Ssd?.FormFactor), new("ReadSpeed", Format(h?.Ssd?.ReadMegabytesPerSecond, "MB/s")),
            new("WriteSpeed", Format(h?.Ssd?.WriteMegabytesPerSecond, "MB/s"))],
        // No HDD/USB specification entities exist; model strings are never parsed as specifications.
        HardwareKind.Hdd => [new("Capacity", null), new("Interface", null), new("FormFactor", null), new("Rpm", null)],
        HardwareKind.Usb => [new("Capacity", null), new("Interface", null), new("ReadSpeed", null), new("WriteSpeed", null)],
        _ => []
    };
    private static string? Format<T>(T? value, string? unit = null) where T : struct => value is null ? null :
        string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.###}{1}", value.Value, unit is null ? "" : " " + unit);
}
