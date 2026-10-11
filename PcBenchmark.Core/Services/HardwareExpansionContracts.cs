using System.Text.Json;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public enum ExpansionMatchStatus { ExactMatch, ReviewRequired, NotFound }
public sealed record ExpansionClaim(string Field, JsonElement Value, string SourceUrl, DateTimeOffset ObservedAt,
    bool Verified = false, string? VerificationReference = null);
public sealed record ExpansionProduct(string Id, HardwareKind Kind, string Brand, string Model, string? Variant,
    string[] PartNumbers, IReadOnlyList<ExpansionClaim> Fields);
public sealed record ExpansionDataset(string SourceKey, string SourceUrl, string Revision, string Sha256,
    string License, string LicenseUrl, string Attribution, string RightsStatus, bool ImportAllowed,
    IReadOnlyList<ExpansionProduct> Products);
public sealed record ExpansionIdentity(int Id, HardwareKind Kind, string Brand, string Model, string[] PartNumbers);
public sealed record ExpansionMatch(string ProductId, ExpansionMatchStatus Status, int? HardwareId, string Reason);

public static class HardwareExpansionRules
{
    public static readonly HardwareKind[] Kinds = [HardwareKind.Motherboard, HardwareKind.PowerSupply, HardwareKind.Case, HardwareKind.CpuCooler];
    public static Type? SpecificationType(HardwareKind kind) => kind switch
    {
        HardwareKind.Motherboard => typeof(MotherboardSpecification), HardwareKind.PowerSupply => typeof(PowerSupplySpecification),
        HardwareKind.Case => typeof(CaseSpecification), HardwareKind.CpuCooler => typeof(CpuCoolerSpecification), _ => null
    };
    public static bool RightsApproved(SpecificationDataSource s) => s.ImportAllowed && s.CommercialReuseVerified && s.UpstreamRightsVerified
        && !string.IsNullOrWhiteSpace(s.PermissionReference) && s.RightsReviewedAt > DateTimeOffset.UnixEpoch && s.RightsReviewedAt <= DateTimeOffset.UtcNow;
    public static bool Https(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0;
    public static bool ValidEvidence(HardwareSpecificationEvidence e) => e.Verified && Https(e.SourceUrl)
        && e.ObservedAt > DateTimeOffset.UnixEpoch && e.ObservedAt <= DateTimeOffset.UtcNow && !string.IsNullOrWhiteSpace(e.VerificationReference);
    public static string Key(string value) => Regex.Replace(value.Normalize().Trim().ToUpperInvariant(), @"\s+", " ");
    public static string BrandKey(string value) => Key(value) switch { "MICRO-STAR INTERNATIONAL" => "MSI", "ASUSTEK" => "ASUS", var v => v };
    public static string ModelKey(string brand, string model)
    {
        var b = Key(brand); var m = Key(model);
        return m.StartsWith(b + " ", StringComparison.Ordinal) ? m[(b.Length + 1)..] : m;
    }
    // Punctuation is preserved: a part number or revision suffix must never be erased to force a match.
    public static string PartKey(string value) => Key(value);
    public static bool ValidPart(string value) => value.Length is >= 3 and <= 160 && value.Any(char.IsLetterOrDigit)
        && Key(value) is not ("UNKNOWN" or "N/A" or "NONE" or "NULL" or "TBD");
    public static Type? FieldType(HardwareKind kind, string field)
    {
        if (field == "HardwareId") return null;
        var property = SpecificationType(kind)?.GetProperty(field);
        if (property != null) return Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        return (kind, field) switch
        {
            (HardwareKind.Cpu, "Socket") or (HardwareKind.Ram, "MemoryType") or (HardwareKind.Ssd or HardwareKind.Hdd, "Connection") => typeof(string),
            (HardwareKind.Cpu or HardwareKind.Gpu, "MaximumPowerWatts") or (HardwareKind.Gpu, "LengthMm" or "HeightMm" or "Slots")
                or (HardwareKind.Ram, "ModuleCount" or "CapacityGb") or (HardwareKind.PowerSupply, "ContinuousWatts")
                or (HardwareKind.Case, "MaxGpuHeightMm" or "MaxGpuSlots") or (HardwareKind.Motherboard, "NvmeSlotCount") => typeof(int),
            (HardwareKind.Motherboard, "BiosSupportedCpuIds") => typeof(int[]),
            (HardwareKind.Motherboard, "StorageConnections") => typeof(string[]), _ => null
        };
    }
    public static bool ValidClaim(HardwareKind kind, ExpansionClaim claim)
    {
        if (!Https(claim.SourceUrl) || claim.ObservedAt <= DateTimeOffset.UnixEpoch || claim.ObservedAt > DateTimeOffset.UtcNow) return false;
        if (claim.Value.ValueKind == JsonValueKind.Undefined || claim.Value.GetRawText().Length > 4000 || claim.SourceUrl.Length > 1000
            || claim.VerificationReference?.Length > 1000) return false;
        var type = FieldType(kind, claim.Field);
        if (type == null) return false;
        var v = claim.Value;
        if (type == typeof(string)) return v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) && v.GetString()!.Length <= (claim.Field == "BiosCompatibilityInformation" ? 2000 : 100);
        if (type == typeof(bool)) return v.ValueKind is JsonValueKind.True or JsonValueKind.False;
        var zero = claim.Field is "M2SlotCount" or "NvmeSlotCount" or "SataPortCount" or "PcieConnectorCount" or "DriveBays25" or "DriveBays35" or "NoiseLevelDb";
        if (type == typeof(int)) return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) && (zero ? n >= 0 : n > 0);
        if (type == typeof(decimal)) return v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) && d >= 0 && d <= 9999.99m;
        if (type == typeof(string[])) return v.ValueKind == JsonValueKind.Array && v.GetArrayLength() is > 0 and <= 100
            && v.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(x.GetString()) && x.GetString()!.Length <= 100);
        if (type == typeof(int[])) return v.ValueKind == JsonValueKind.Array && v.GetArrayLength() is > 0 and <= 10000
            && v.EnumerateArray().All(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var n) && n > 0);
        return false;
    }
}

public static class HardwareExpansionMatcher
{
    public static ExpansionMatch Match(ExpansionProduct product, IReadOnlyList<ExpansionIdentity> sql, IReadOnlyList<ExpansionProduct> source)
    {
        if (product.PartNumbers.Any(p => !HardwareExpansionRules.ValidPart(p)))
            return new(product.Id, ExpansionMatchStatus.ReviewRequired, null, "Invalid or placeholder source part number.");
        var brand = HardwareExpansionRules.BrandKey(product.Brand);
        var model = HardwareExpansionRules.ModelKey(product.Brand, product.Model);
        var parts = product.PartNumbers.Select(HardwareExpansionRules.PartKey).ToHashSet();
        bool SameModel(string b, string m) => model == HardwareExpansionRules.ModelKey(b, m);
        bool SameParts(string[] ps) => ps.Any(p => parts.Contains(HardwareExpansionRules.PartKey(p)));
        var duplicate = source.Count(p => p.Kind == product.Kind && HardwareExpansionRules.BrandKey(p.Brand) == brand
            && (SameModel(p.Brand, p.Model) && p.Variant == product.Variant || SameParts(p.PartNumbers))) > 1;
        if (duplicate) return new(product.Id, ExpansionMatchStatus.ReviewRequired, null, "Duplicate source model/part identity.");
        var candidates = sql.Where(h => h.Kind == product.Kind && HardwareExpansionRules.BrandKey(h.Brand) == brand
            && (SameModel(h.Brand, h.Model) || SameParts(h.PartNumbers))).ToArray();
        if (candidates.Length == 0) return new(product.Id, ExpansionMatchStatus.NotFound, null, "No complete SQL model/part identity; onboarding review required.");
        if (candidates.Length != 1) return new(product.Id, ExpansionMatchStatus.ReviewRequired, null, "Ambiguous SQL identity.");
        var h = candidates[0];
        if (product.Variant != null && !HardwareExpansionRules.Key(h.Model).Contains(HardwareExpansionRules.Key(product.Variant), StringComparison.Ordinal))
            return new(product.Id, ExpansionMatchStatus.ReviewRequired, h.Id, "Variant not established by SQL identity.");
        if (!SameModel(h.Brand, h.Model) || product.PartNumbers.Any(p => !HardwareExpansionRules.ValidPart(p))
            || parts.Count > 0 && h.PartNumbers.Length > 0 && !SameParts(h.PartNumbers))
            return new(product.Id, ExpansionMatchStatus.ReviewRequired, h.Id, "Model/part-number conflict.");
        return new(product.Id, ExpansionMatchStatus.ExactMatch, h.Id, "Unique full brand/model and non-conflicting variant/part identity.");
    }
}
