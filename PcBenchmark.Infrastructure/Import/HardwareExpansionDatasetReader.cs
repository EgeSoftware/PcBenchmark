using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualBasic.FileIO;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Infrastructure.Import;

public sealed record ExpansionInput(string Adapter, string Path, string Revision, HardwareKind? Kind = null);

public static class HardwareExpansionDatasetReader
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() }, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    public static async Task<ExpansionDataset> ReadAsync(ExpansionInput input, CancellationToken ct = default)
    {
        if (input.Revision.Length != 40 || !input.Revision.All(char.IsAsciiHexDigit)) throw new InvalidDataException("Pinned 40-character source revision required.");
        var files = Directory.Exists(input.Path) ? Directory.GetFiles(input.Path, "*.json", System.IO.SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray() : [input.Path];
        if (files.Length is < 1 or > 20000) throw new InvalidDataException("Invalid snapshot file count.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var products = new List<ExpansionProduct>();
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var bytes = await File.ReadAllBytesAsync(file, ct);
            if (bytes.Length > 50_000_000) throw new InvalidDataException("Snapshot file too large.");
            // Length-prefixed paths and contents prevent collisions between directory snapshots.
            var name = Encoding.UTF8.GetBytes(Directory.Exists(input.Path) ? System.IO.Path.GetRelativePath(input.Path, file).Replace('\\', '/') : System.IO.Path.GetFileName(file));
            hash.AppendData(BitConverter.GetBytes(name.Length)); hash.AppendData(name); hash.AppendData(BitConverter.GetBytes(bytes.Length)); hash.AppendData(bytes);
            if (System.IO.Path.GetExtension(file).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                if (input.Adapter != "exchange") throw new InvalidDataException("CSV adapter is exchange; source CSV must be normalized explicitly.");
                products.AddRange(ReadCsv(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'))); continue;
            }
            var text = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            using var document = JsonDocument.Parse(text); var root = document.RootElement; RejectDuplicateProperties(root);
            if (input.Adapter == "exchange") products.AddRange(JsonSerializer.Deserialize<ExpansionProduct[]>(text, Json) ?? throw new InvalidDataException("Expected product array."));
            else if (input.Adapter == "iblessi")
            {
                foreach (var (category, kind) in new[] { ("motherboard", HardwareKind.Motherboard), ("psu", HardwareKind.PowerSupply), ("case", HardwareKind.Case) })
                    if (root.TryGetProperty(category, out var rows)) foreach (var row in rows.EnumerateArray()) products.Add(Map(row, input, kind, Text(row, "id")!, file));
            }
            else if (input.Adapter == "docyx")
            {
                var kind = input.Kind ?? System.IO.Path.GetFileNameWithoutExtension(file) switch
                { "motherboard" => HardwareKind.Motherboard, "power-supply" => HardwareKind.PowerSupply, "case" => HardwareKind.Case, "cpu-cooler" => HardwareKind.CpuCooler, _ => throw new InvalidDataException("Unknown category.") };
                var index = 0;
                foreach (var row in root.EnumerateArray()) products.Add(Map(row, input, kind, System.IO.Path.GetFileNameWithoutExtension(file) + ":" + ++index, file));
            }
            else if (input.Adapter == "buildcores")
            {
                var kind = input.Kind ?? System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(file)) switch
                { "Motherboard" => HardwareKind.Motherboard, "PSU" => HardwareKind.PowerSupply, "PCCase" => HardwareKind.Case, "CPUCooler" => HardwareKind.CpuCooler, _ => throw new InvalidDataException("Unknown category.") };
                products.Add(Map(root, input, kind, Text(root, "opendb_id")!, file));
            }
            else throw new InvalidDataException("Unknown expansion adapter.");
        }
        products = products.Select(p => p with { Fields = p.Fields.Select(f => f with { Verified = false, VerificationReference = null }).ToArray() }).ToList();
        ValidateProducts(products);
        var (url, license, licenseUrl, attribution, rights) = input.Adapter switch
        {
            "docyx" => ("https://github.com/docyx/pc-part-dataset", "MIT", "https://github.com/docyx/pc-part-dataset/blob/" + input.Revision + "/LICENSE", "docyx / PCPartPicker; retain MIT notice", "PCPartPickerUpstreamRightsUnverified"),
            "iblessi" => ("https://github.com/iBlessi/pc-builder-parts", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/", "TechFuelHQ PC Builder Parts Dataset; link source/license and describe changes", "UpstreamRightsUnverified"),
            "buildcores" => ("https://github.com/buildcores/buildcores-open-db", "CC BY-NC-SA 4.0", "https://creativecommons.org/licenses/by-nc-sa/4.0/", "BuildCores OpenDB contributors; retain NOTICE; identify revision and changes", "WrittenCommercialGrantRequired"),
            _ => ("https://example.invalid/permission-required", "Unverified", "https://example.invalid/permission-required", "Separate rights review required", "PermissionRequired")
        };
        return new(input.Adapter + ":" + (input.Adapter == "docyx" ? System.IO.Path.GetFileNameWithoutExtension(input.Path) : "expansion"), url,
            input.Revision, Convert.ToHexString(hash.GetHashAndReset()), license, licenseUrl, attribution, rights, false, products);
    }
    private static ExpansionProduct Map(JsonElement r, ExpansionInput input, HardwareKind kind, string id, string file)
    {
        var now = DateTimeOffset.UtcNow;
        var m = input.Adapter == "buildcores" ? r.GetProperty("metadata") : r;
        var model = Text(m, input.Adapter == "iblessi" ? "model" : "name") ?? "";
        var brand = Text(m, input.Adapter == "iblessi" ? "vendor" : "manufacturer") ?? BrandPrefix(model);
        var url = input.Adapter switch
        {
            "iblessi" => Text(r, "source") ?? $"https://github.com/iBlessi/pc-builder-parts/blob/{input.Revision}/pc-builder-parts.json",
            "docyx" => $"https://github.com/docyx/pc-part-dataset/blob/{input.Revision}/data/json/{System.IO.Path.GetFileName(file)}",
            _ => $"https://github.com/buildcores/buildcores-open-db/blob/{input.Revision}/open-db/{System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(file))}/{System.IO.Path.GetFileName(file)}"
        };
        var fields = new List<ExpansionClaim>();
        void Add(string field, JsonElement value)
        {
            if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined || value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 0) return;
            var claim = new ExpansionClaim(field, value.Clone(), url, now);
            if (HardwareExpansionRules.ValidClaim(kind, claim)) fields.Add(claim);
        }
        void Copy(string field, string path)
        {
            var value = r;
            foreach (var part in path.Split('.')) if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(part, out value)) return;
            Add(field, value);
        }
        if (kind == HardwareKind.Motherboard)
        {
            Copy("Socket", "socket"); Copy("Chipset", "chipset"); Copy("FormFactor", "form_factor");
            Copy("MemoryType", input.Adapter == "buildcores" ? "memory.ram_type" : "ram_type");
            Copy("MemorySlotCount", input.Adapter == "buildcores" ? "memory.slots" : input.Adapter == "iblessi" ? "ram_slots" : "memory_slots");
            Copy("MaximumMemoryGb", input.Adapter == "buildcores" ? "memory.max" : input.Adapter == "iblessi" ? "ram_max_gb" : "max_memory");
            if (input.Adapter == "iblessi") { Copy("M2SlotCount", "m2_slots"); Copy("PcieVersion", "pcie_gen"); }
            // M.2 count alone does not establish NVMe protocol or independent lanes. BIOS support is never inferred.
        }
        if (kind == HardwareKind.PowerSupply)
        {
            Copy("RatedPowerWatts", input.Adapter == "iblessi" ? "wattage_w" : "wattage");
            Copy("EfficiencyCertification", input.Adapter == "buildcores" ? "efficiency_rating" : "efficiency");
            Copy("FormFactor", input.Adapter == "docyx" ? "type" : "form_factor"); Copy("Modularity", "modular");
            if (input.Adapter == "buildcores") { Copy("LengthMm", "length"); Copy("PcieConnectorCount", "connectors.pcie_6_plus_2_pin"); }
            // PCIe 5 connector counts do not establish legacy PCIe counts or 12VHPWR/12V-2x6 interchangeability.
        }
        if (kind == HardwareKind.Case)
        {
            Copy("SupportedMotherboardFormFactors", input.Adapter == "iblessi" ? "supports_form_factors" : "supported_motherboard_form_factors");
            Copy("MaxGpuLengthMm", input.Adapter == "iblessi" ? "max_gpu_length_mm" : "max_video_card_length");
            Copy("MaxCpuCoolerHeightMm", input.Adapter == "iblessi" ? "max_cpu_cooler_mm" : "max_cpu_cooler_height");
            Copy("SupportedPsuFormFactors", "supported_power_supply_form_factors");
            Copy("DriveBays25", "internal_2_5_bays"); Copy("DriveBays35", input.Adapter == "docyx" ? "internal_35_bays" : "internal_3_5_bays");
        }
        if (kind == HardwareKind.CpuCooler)
        {
            Copy("SupportedSockets", "cpu_sockets"); Copy("HeightMm", "height"); Copy("RadiatorSizeMm", "radiator_size");
            Copy("FanSizeMm", "fan_size"); Copy("FanCount", "fan_quantity");
            if (input.Adapter == "docyx") Copy("NoiseLevelDb", "noise_level"); // ranges remain absent from a scalar projection
        }
        var parts = m.TryGetProperty("part_numbers", out var pn) && pn.ValueKind == JsonValueKind.Array ? pn.EnumerateArray().Select(p => p.GetString() ?? "").ToList() : [];
        if (r.TryGetProperty("identifiers", out var identifiers) && identifiers.TryGetProperty("identifiers", out var values))
            parts.AddRange(values.EnumerateArray().Where(v => Text(v, "type") == "mpn").Select(v => Text(v, "value") ?? ""));
        return new(id, kind, brand, model, input.Adapter == "buildcores" ? Text(m, "variant") : null,
            parts.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), fields);
    }
    public static void ValidateProducts(IReadOnlyList<ExpansionProduct> products)
    {
        if (products.Count > 20000 || products.Any(p => p == null || !HardwareExpansionRules.Kinds.Contains(p.Kind)
            || string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 120 || string.IsNullOrWhiteSpace(p.Brand) || p.Brand.Length > 100
            || string.IsNullOrWhiteSpace(p.Model) || p.Model.Length > 400 || p.Variant?.Length > 200
            || p.PartNumbers == null || p.PartNumbers.Length > 100 || p.PartNumbers.Any(pn => pn == null)
            || p.Fields == null || p.Fields.Count > 60 || p.Fields.Any(f => f == null || !HardwareExpansionRules.ValidClaim(p.Kind, f))
            || p.Fields.GroupBy(f => f.Field).Any(g => g.Count() > 1))) throw new InvalidDataException("Invalid expansion product/claim.");
        if (products.GroupBy(p => p.Id).Any(g => g.Count() > 1)) throw new InvalidDataException("Duplicate source product IDs.");
    }
    private static IEnumerable<ExpansionProduct> ReadCsv(string text)
    {
        using var reader = new TextFieldParser(new StringReader(text)) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
        reader.SetDelimiters(",");
        string[] header = ["Id", "Kind", "Brand", "Model", "Variant", "PartNumbersJson", "FieldsJson"];
        if (reader.EndOfData || !reader.ReadFields()!.SequenceEqual(header)) throw new InvalidDataException("Invalid exchange CSV header.");
        while (!reader.EndOfData)
        {
            var row = reader.ReadFields()!;
            if (row.Length != header.Length || !Enum.TryParse<HardwareKind>(row[1], out var kind) || !HardwareExpansionRules.Kinds.Contains(kind)
                || row[1] != kind.ToString()) throw new InvalidDataException("Invalid exchange CSV category/columns.");
            var fields = JsonSerializer.Deserialize<ExpansionClaim[]>(row[6], Json) ?? throw new InvalidDataException("Missing claims.");
            // CSV and downloaded JSON are observations, never an approval path.
            yield return new(row[0], kind, row[2], row[3], row[4].Length == 0 ? null : row[4],
                JsonSerializer.Deserialize<string[]>(row[5]) ?? [], fields.Select(f => f with { Verified = false, VerificationReference = null }).ToArray());
        }
    }
    private static string? Text(JsonElement row, string field) => row.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static string BrandPrefix(string model)
    {
        string[] known = ["Cooler Master", "be quiet!", "Fractal Design", "Gelid Solutions", "Silverstone", "Thermalright", "Deepcool"];
        return known.FirstOrDefault(b => model.StartsWith(b + " ", StringComparison.OrdinalIgnoreCase)) ?? model.Split(' ')[0];
    }
    private static void RejectDuplicateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        { var names = new HashSet<string>(); foreach (var p in value.EnumerateObject()) { if (!names.Add(p.Name)) throw new InvalidDataException("Duplicate JSON property."); RejectDuplicateProperties(p.Value); } }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var v in value.EnumerateArray()) RejectDuplicateProperties(v);
    }
}
