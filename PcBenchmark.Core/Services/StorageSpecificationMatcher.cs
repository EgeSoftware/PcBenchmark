using System.Globalization;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public static class StorageSpecificationMatcher
{
    public static string Key(string text) => Regex.Replace(text.Normalize().Trim().ToUpperInvariant(), @"\s+", " ");
    public static string BrandKey(string text) => Key(text) switch
    { "WESTERN DIGITAL" or "WDC" or "WD" => "WD", "G.SKILL" or "G. SKILL" => "G.SKILL", _ => Key(text) };
    public static bool ValidPart(string part) => part.Length is >= 3 and <= 100 &&
        !Guid.TryParse(part, out _) && Regex.IsMatch(part, @"^[A-Za-z0-9][A-Za-z0-9._/ +\-]*$") && part.Any(char.IsDigit);
    public static string ModelKey(string brand, string model)
    {
        var value = Key(model); var prefix = Key(brand) + " ";
        return value.StartsWith(prefix, StringComparison.Ordinal) ? value[prefix.Length..] : value;
    }
    public static string? NormalizeUsb(string original) => Key(original) switch
    {
        "USB 2.0" => "USB 2.0", "USB 3.0" or "USB 3.1 GEN 1" or "USB 3.2 GEN 1" or "USB 3.2 GEN 1X1" => "USB 3.2 Gen 1",
        "USB 3.1 GEN 2" or "USB 3.2 GEN 2" or "USB 3.2 GEN 2X1" => "USB 3.2 Gen 2",
        "USB 3.2 GEN 2X2" => "USB 3.2 Gen 2x2", "USB4" => "USB4", _ => null
    };
    public static bool AllowedField(HardwareKind kind, StorageField field) => field == StorageField.CapacityGb || kind switch
    {
        HardwareKind.Ram => field is StorageField.MemoryType or StorageField.SpeedMtPerSecond or StorageField.ReportedSpeedMhz or
            StorageField.ModuleCount or StorageField.ModuleCapacityGb or StorageField.CasLatency or StorageField.Voltage or
            StorageField.FormFactor or StorageField.Ecc or StorageField.Registration,
        HardwareKind.Ssd => field is StorageField.ConnectionBus or StorageField.Protocol or StorageField.PcieGeneration or StorageField.FormFactor or
            StorageField.ReadMegabytesPerSecond or StorageField.WriteMegabytesPerSecond or StorageField.Tbw or StorageField.RandomReadIops or
            StorageField.RandomWriteIops or StorageField.DramCache,
        HardwareKind.Hdd => field is StorageField.ConnectionBus or StorageField.FormFactor or StorageField.Rpm or StorageField.CacheMb or
            StorageField.ReadMegabytesPerSecond or StorageField.WriteMegabytesPerSecond or StorageField.RecordingTechnology,
        HardwareKind.Usb => field is StorageField.UsbStandard or StorageField.UsbStandardOriginal or StorageField.Connector or StorageField.DeviceClass or
            StorageField.ReadMegabytesPerSecond or StorageField.WriteMegabytesPerSecond,
        _ => false
    };
    public static string? Validate(StorageClaim claim, HardwareKind kind, DateTimeOffset now)
    {
        if (!AllowedField(kind, claim.Field)) return "Field is not valid for this category.";
        if (string.IsNullOrWhiteSpace(claim.Value) || claim.Value.Length > 200) return "Empty/oversized value.";
        if (!Uri.TryCreate(claim.SourceUrl, UriKind.Absolute, out var url) || url.Scheme != "https") return "Missing HTTPS field source.";
        if (claim.ObservedAt > now || claim.ObservedAt.Year < 1970) return "Invalid observation date.";
        var unit = Unit(claim.Field);
        if (unit != null)
        {
            if (claim.Unit != unit || !decimal.TryParse(claim.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) || n <= 0)
                return "Invalid positive number or unit.";
            var max = claim.Field switch { StorageField.ModuleCount => 64m, StorageField.Voltage => 10m,
                StorageField.CasLatency => 200m, StorageField.Rpm => 30000m, _ => 1000000000m };
            if (n > max || (claim.Field != StorageField.Voltage && n != decimal.Truncate(n))) return "Out-of-range/non-integral value.";
        }
        if (claim.Verified && string.IsNullOrWhiteSpace(claim.VerificationReference)) return "Verification reference missing.";
        if (claim.Field == StorageField.UsbStandard && NormalizeUsb(claim.Value) != claim.Value) return "Ambiguous USB generation.";
        if (claim.Field == StorageField.MemoryType && claim.Value is not ("DDR3" or "DDR4" or "DDR5")) return "Unsupported DDR generation.";
        return null;
    }
    public static string? Unit(StorageField field) => field switch
    {
        StorageField.CapacityGb or StorageField.ModuleCapacityGb => "GB", StorageField.SpeedMtPerSecond => "MT/s",
        StorageField.ReportedSpeedMhz => "MHz", StorageField.ModuleCount or StorageField.CasLatency => "count",
        StorageField.Voltage => "V", StorageField.ReadMegabytesPerSecond or StorageField.WriteMegabytesPerSecond => "MB/s",
        StorageField.Tbw => "TB", StorageField.RandomReadIops or StorageField.RandomWriteIops => "IOPS",
        StorageField.Rpm => "RPM", StorageField.CacheMb => "MB", _ => null
    };
    // Hints are used only to reject/suggest identities; NEVER as proposed technical values.
    public static IReadOnlyDictionary<StorageField, string> IdentityHints(HardwareKind kind, string model)
    {
        var fields = new Dictionary<StorageField, string>(); var text = Key(model);
        var capacity = Regex.Matches(text, @"(?<![\w.])(?<n>\d+(?:\.\d+)?)\s*(?<u>TB|GB)\b");
        var kit = Regex.Match(text, @"(?<q>\d+)\s*X\s*(?<c>\d+)\s*GB\b");
        if (kind == HardwareKind.Ram && kit.Success)
        {
            var q = int.Parse(kit.Groups["q"].Value); var c = int.Parse(kit.Groups["c"].Value);
            fields[StorageField.CapacityGb] = ((long)q * c).ToString(CultureInfo.InvariantCulture);
            fields[StorageField.ModuleCount] = q.ToString(); fields[StorageField.ModuleCapacityGb] = c.ToString();
        }
        else if (capacity.Count == 1)
        {
            var m = capacity[0]; var n = decimal.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
            fields[StorageField.CapacityGb] = (n * (m.Groups["u"].Value == "TB" ? 1000 : 1)).ToString("0.###", CultureInfo.InvariantCulture);
        }
        if (kind == HardwareKind.Ram)
        {
            var speed = Regex.Match(text, @"\b(DDR[345])[ -]+(\d{3,5})\b");
            if (speed.Success) { fields[StorageField.MemoryType] = speed.Groups[1].Value; fields[StorageField.SpeedMtPerSecond] = speed.Groups[2].Value; }
            var cl = Regex.Match(text, @"\bC(?:L)?(\d{1,3})\b"); if (cl.Success) fields[StorageField.CasLatency] = cl.Groups[1].Value;
        }
        var rpm = Regex.Match(text, @"\b(\d{4,5})\s*RPM\b"); if (rpm.Success) fields[StorageField.Rpm] = rpm.Groups[1].Value;
        if (text.Contains("NVME")) fields[StorageField.Protocol] = "NVMe";
        if (text.Contains("SATA")) fields[StorageField.ConnectionBus] = "SATA";
        if (text.Contains("SAS")) fields[StorageField.ConnectionBus] = "SAS";
        if (text.Contains("M.2")) fields[StorageField.FormFactor] = "M.2";
        return fields;
    }
    public static string FamilyKey(string brand, string model) => Key(Regex.Replace(ModelKey(brand, model),
        @"\b(?:DDR[345]|\d+(?:\.\d+)?\s*(?:GB|TB)|\d+X\d+GB|C(?:L)?\d+|\d{3,5}|NVME|PCIE|M\.2)\b|\([^)]*\)", " "));
    public static StorageMatch Match(StorageIdentity hardware, StorageDataset source, DateTimeOffset now, StorageMatchIndex? index = null)
    {
        index ??= new(source);
        if (!ReferenceEquals(index.Source, source)) throw new ArgumentException("Index must belong to this snapshot.");
        var parts = hardware.PartNumbers.Where(ValidPart).Select(Key).ToHashSet();
        var prefix = (hardware.Kind, BrandKey(hardware.Brand));
        var partMatches = parts.SelectMany(p => index.Parts.GetValueOrDefault((prefix.Kind, prefix.Item2, p), [])).Distinct().ToArray();
        var modelMatches = index.Models.GetValueOrDefault((prefix.Kind, prefix.Item2, ModelKey(hardware.Brand, hardware.Model)), []);
        var candidates = partMatches.Length > 0 ? partMatches : modelMatches.Length > 0 ? modelMatches :
            FamilyKey(hardware.Brand, hardware.Model).Length >= 3 ? index.Families.GetValueOrDefault((prefix.Kind, prefix.Item2, FamilyKey(hardware.Brand, hardware.Model)), []) : [];
        if (candidates.Length == 0) return new(hardware, source.SourceKey, StorageMatchStatus.NotFound, "No full identity/part-number/family candidate.", [], [], []);
        var errors = new List<string>(); var status = StorageMatchStatus.ReviewRequired;
        if (candidates.Length == 1 && (partMatches.Length == 1 || modelMatches.Length == 1))
        {
            var p = candidates[0]; errors.AddRange(p.Issues);
            if (p.SourceVerifiedAt > now) errors.Add("Future source verification date.");
            if (p.PartNumbers.Any(part => !ValidPart(part))) errors.Add("Invalid/placeholder source part number.");
            foreach (var f in p.Fields) { var error = Validate(f, p.Kind, now); if (error != null) errors.Add($"{f.Field}: {error}"); }
            if (p.Fields.GroupBy(f => f.Field).Any(g => g.Count() > 1)) errors.Add("Duplicate field claims.");
            if (p.Kind == HardwareKind.Usb && p.Fields.Any(f => f.Field == StorageField.UsbStandard))
            {
                var original = p.Fields.FirstOrDefault(f => f.Field == StorageField.UsbStandardOriginal)?.Value;
                var normalized = p.Fields.First(f => f.Field == StorageField.UsbStandard).Value;
                if (original == null || NormalizeUsb(original) != normalized) errors.Add("Original USB designation missing or contradicts normalization.");
            }
            if (parts.Count > 0 && p.PartNumbers.Count > 0 && partMatches.Length == 0) errors.Add("Part-number conflict.");
            var hints = IdentityHints(hardware.Kind, hardware.Model);
            var sourceHints = IdentityHints(p.Kind, p.Model);
            foreach (var hint in hints)
                if (sourceHints.TryGetValue(hint.Key, out var sourceHint) && Key(sourceHint) != Key(hint.Value))
                    errors.Add($"Source/SQL variant identity differs: {hint.Key}");
            if (hints.GetValueOrDefault(StorageField.Protocol) == "NVMe" && p.Fields.Any(f => f.Field == StorageField.ConnectionBus && f.Value is "SATA" or "SAS"))
                errors.Add("NVMe identity contradicts source connection bus.");
            foreach (var f in p.Fields)
            {
                if (hardware.KnownFields.TryGetValue(f.Field, out var v) && Key(v) != Key(f.Value)) errors.Add($"Existing field conflict: {f.Field}");
                if (hints.TryGetValue(f.Field, out v) && Key(v) != Key(f.Value) &&
                    !(f.Field == StorageField.FormFactor && v == "M.2" && f.Value.StartsWith("M.2", StringComparison.OrdinalIgnoreCase)))
                    errors.Add($"Identity variant conflict: {f.Field}");
            }
            if (!p.Fields.Any(f => f.Field == StorageField.CapacityGb) || !hints.ContainsKey(StorageField.CapacityGb) && partMatches.Length == 0)
                errors.Add("Capacity variant identity not established.");
            var values = p.Fields.GroupBy(f => f.Field).ToDictionary(g => g.Key, g => g.First().Value);
            if (hardware.Kind == HardwareKind.Ram && values.TryGetValue(StorageField.ModuleCount, out var q) &&
                values.TryGetValue(StorageField.ModuleCapacityGb, out var c) && values.TryGetValue(StorageField.CapacityGb, out var total) &&
                decimal.TryParse(q, out var nq) && decimal.TryParse(c, out var nc) && decimal.TryParse(total, out var nt) && nq * nc != nt)
                errors.Add("RAM kit capacity contradicts module layout.");
            if (errors.Count == 0) status = StorageMatchStatus.ExactMatch;
        }
        else errors.Add("Partial family or duplicate source identity; manual review required.");
        var potential = status == StorageMatchStatus.ExactMatch ? candidates[0].Fields.Where(f => !hardware.KnownFields.ContainsKey(f.Field)).ToArray() : [];
        return new(hardware, source.SourceKey, status, status == StorageMatchStatus.ExactMatch ?
            "Exact identity only; rights and technical verification are independent." : "Identity/variant/field review required.",
            candidates.Select(p => p.Id).ToArray(), potential, errors);
    }
}

public sealed class StorageMatchIndex
{
    public StorageDataset Source { get; }
    internal Dictionary<(HardwareKind, string, string), StorageProduct[]> Parts { get; }
    internal Dictionary<(HardwareKind, string, string), StorageProduct[]> Models { get; }
    internal Dictionary<(HardwareKind, string, string), StorageProduct[]> Families { get; }
    public StorageMatchIndex(StorageDataset source)
    {
        Source = source;
        Models = source.Products.GroupBy(p => (p.Kind, StorageSpecificationMatcher.BrandKey(p.Brand), StorageSpecificationMatcher.ModelKey(p.Brand, p.Model))).ToDictionary(g => g.Key, g => g.ToArray());
        Families = source.Products.GroupBy(p => (p.Kind, StorageSpecificationMatcher.BrandKey(p.Brand), StorageSpecificationMatcher.FamilyKey(p.Brand, p.Model))).ToDictionary(g => g.Key, g => g.ToArray());
        Parts = source.Products.SelectMany(p => p.PartNumbers.Where(StorageSpecificationMatcher.ValidPart).Select(part => new { p, part }))
            .GroupBy(x => (x.p.Kind, StorageSpecificationMatcher.BrandKey(x.p.Brand), StorageSpecificationMatcher.Key(x.part))).ToDictionary(g => g.Key, g => g.Select(x => x.p).Distinct().ToArray());
    }
}
