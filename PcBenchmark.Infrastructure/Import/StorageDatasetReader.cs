using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Infrastructure.Import;

public sealed record StorageInput(string Adapter, string Path, string Revision);
public static class StorageDatasetReader
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    public static async Task<StorageDataset> ReadAsync(StorageInput input, CancellationToken ct = default)
    {
        if (!Regex.IsMatch(input.Revision, "^[a-fA-F0-9]{40}$")) throw new InvalidDataException("Pinned 40-character revision required.");
        var files = input.Adapter == "buildcores" ? Directory.GetFiles(input.Path, "*.json", SearchOption.AllDirectories).Order().ToArray() : [input.Path];
        if (files.Length > 20000) throw new InvalidDataException("Dataset exceeds file limit.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var products = new List<StorageProduct>(); var excluded = 0; var total = 0; var now = DateTimeOffset.UtcNow;
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
            if (stream.Length > 16 * 1024 * 1024) throw new InvalidDataException("Dataset file exceeds 16 MiB.");
            using var memory = new MemoryStream(); await stream.CopyToAsync(memory, ct); var bytes = memory.ToArray();
            // Ordered relative path + contents: identical snapshot has identical aggregate hash.
            hash.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(input.Adapter == "buildcores" ? input.Path : Path.GetDirectoryName(Path.GetFullPath(file))!, file).Replace('\\', '/') + "\0"));
            hash.AppendData(bytes);
            if (input.Adapter == "reviewed-csv")
            {
                products.AddRange(ParseCsv(Encoding.UTF8.GetString(bytes))); total = products.Count; continue;
            }
            var jsonBytes = input.Adapter == "docyx" && Path.GetExtension(file).Equals(".csv", StringComparison.OrdinalIgnoreCase)
                ? JsonSerializer.SerializeToUtf8Bytes(ParseDocyxCsv(Encoding.UTF8.GetString(bytes), Path.GetFileNameWithoutExtension(file), ct)) : bytes;
            using var doc = JsonDocument.Parse(jsonBytes, new() { MaxDepth = 64 }); var root = doc.RootElement;
            RejectDuplicateProperties(root);
            if (input.Adapter == "reviewed-json")
            {
                products.AddRange(JsonSerializer.Deserialize<StorageProduct[]>(bytes, Options) ?? throw new InvalidDataException("Expected products array."));
                total = products.Count;
            }
            else if (input.Adapter == "iblessi")
            {
                foreach (var category in new[] { "ram", "storage" })
                foreach (var r in root.GetProperty(category).EnumerateArray())
                { ct.ThrowIfCancellationRequested(); total++; products.Add(PcBuilder(r, category == "ram" ? HardwareKind.Ram : HardwareKind.Ssd, input, now)); }
            }
            else if (input.Adapter == "docyx")
            {
                var category = Path.GetFileNameWithoutExtension(file);
                foreach (var r in root.EnumerateArray())
                {
                    ct.ThrowIfCancellationRequested();
                    total++;
                    // External drive is NOT a flash USB product; unknown media stays excluded.
                    var kind = category == "memory" ? HardwareKind.Ram : category == "internal-hard-drive" ?
                        Text(r, "type") == "SSD" ? HardwareKind.Ssd : Number(r, "type") != null ? HardwareKind.Hdd : (HardwareKind?)null : null;
                    if (kind == null) { excluded++; continue; }
                    products.Add(Docyx(r, kind.Value, input, category + ":" + total, now));
                }
            }
            else if (input.Adapter == "buildcores")
            {
                total++;
                var kind = Path.GetFileName(Path.GetDirectoryName(file)) == "RAM" ? HardwareKind.Ram : Text(root, "storage_type") switch
                { "SSD" => HardwareKind.Ssd, "HDD" => HardwareKind.Hdd, _ => (HardwareKind?)null };
                if (kind == null) { excluded++; continue; }
                products.Add(BuildCores(root, kind.Value, input, now));
            }
            else throw new InvalidDataException("Unknown storage adapter.");
        }
        if (products.Count > 25000) throw new InvalidDataException("Dataset exceeds product limit.");
        if (products.Any(p => p is null || string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 120 || p.Model is null || p.Model.Length > 400 || p.Brand is null || p.Brand.Length > 100 ||
            p.PartNumbers is null || p.Fields is null || p.Issues is null || p.PartNumbers.Any(pn => pn is null) || p.Fields.Any(f => f is null) ||
            p.Kind is not (HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd or HardwareKind.Usb) || p.PartNumbers.Count > 100 || p.Fields.Count > 40))
            throw new InvalidDataException("Invalid product identity/field bounds.");
        if (products.GroupBy(p => p.Id).Any(g => g.Count() > 1)) throw new InvalidDataException("Duplicate source product IDs.");
        var sha = Convert.ToHexString(hash.GetHashAndReset());
        var (name, url, license, licenseUrl, attribution, rights) = input.Adapter switch
        {
            "docyx" => ("docyx PC Part Dataset", "https://github.com/docyx/pc-part-dataset", "MIT", "https://github.com/docyx/pc-part-dataset/blob/" + input.Revision + "/LICENSE", "docyx / PCPartPicker", "ScrapedPCPartPickerRightsUnverified"),
            "iblessi" => ("TechFuel HQ PC Builder Parts", "https://github.com/iBlessi/pc-builder-parts", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/", "TechFuel HQ — https://techfuelhq.com/", "UpstreamRightsUnverified"),
            "buildcores" => ("BuildCores OpenDB", "https://github.com/buildcores/buildcores-open-db", "CC BY-NC-SA 4.0", "https://creativecommons.org/licenses/by-nc-sa/4.0/", "BuildCores OpenDB contributors; retain NOTICE.md", "WrittenCommercialGrantRequired"),
            _ => ("Local reviewed evidence", "https://example.invalid/permission-required", "Unverified", "https://example.invalid/permission-required", "Must be approved separately", "PermissionRequired")
        };
        // Neither source document claims nor a caller-supplied CSV can grant import permission.
        return new(input.Adapter + ":" + (input.Adapter == "docyx" ? Path.GetFileNameWithoutExtension(input.Path) : "storage"), name, url,
            license, licenseUrl, input.Revision, sha, attribution,
            "Storage-only projection; prices/images excluded; explicit fields only; identity hints never persisted; original USB values retained.",
            now, false, rights, total, excluded, products);
    }
    private static StorageProduct PcBuilder(JsonElement r, HardwareKind kind, StorageInput input, DateTimeOffset now)
    {
        var id = Text(r, "id")!; var url = Text(r, "source_url") ?? Text(r, "url");
        var issues = new List<string>(); var fields = new List<StorageClaim>();
        var observed = now; DateTimeOffset? sourceVerifiedAt = null;
        if (DateTimeOffset.TryParse(Text(r, "last_verified"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
        { sourceVerifiedAt = date; if (date > now) issues.Add("Future last_verified."); }
        if (url == null) issues.Add("Product-level upstream source missing.");
        var source = url ?? $"https://github.com/iBlessi/pc-builder-parts/blob/{input.Revision}/pc-builder-parts.json";
        Add(fields, StorageField.CapacityGb, Number(r, "capacity_gb"), source, observed);
        if (kind == HardwareKind.Ram)
        {
            Add(fields, StorageField.MemoryType, Text(r, "ram_type"), source, observed);
            Add(fields, StorageField.SpeedMtPerSecond, Number(r, "speed_mtps"), source, observed);
            Add(fields, StorageField.CasLatency, Number(r, "cas_latency"), source, observed);
            // Kit is an explicit source field, not a model-name inference.
            var kit = Regex.Match(Text(r, "kit") ?? "", @"^(\d+)x(\d+)GB$", RegexOptions.IgnoreCase);
            if (kit.Success) { Add(fields, StorageField.ModuleCount, kit.Groups[1].Value, source, observed); Add(fields, StorageField.ModuleCapacityGb, kit.Groups[2].Value, source, observed); }
        }
        else
        {
            Add(fields, StorageField.FormFactor, Text(r, "form_factor"), source, observed);
            Add(fields, StorageField.ReadMegabytesPerSecond, Number(r, "read_mbps"), source, observed);
            Add(fields, StorageField.WriteMegabytesPerSecond, Number(r, "write_mbps"), source, observed);
            Interface(fields, Text(r, "interface"), kind, source, observed);
        }
        return new(id, kind, Text(r, "vendor") ?? "", Text(r, "model") ?? "", [], fields, issues, url, sourceVerifiedAt);
    }
    private static StorageProduct Docyx(JsonElement r, HardwareKind kind, StorageInput input, string id, DateTimeOffset now)
    {
        var name = Text(r, "name") ?? ""; var brand = BrandPrefix(name); var fields = new List<StorageClaim>();
        var url = $"https://github.com/docyx/pc-part-dataset/blob/{input.Revision}/data/{(Path.GetExtension(input.Path) == ".csv" ? "csv" : "json")}/{Path.GetFileName(input.Path)}";
        if (kind == HardwareKind.Ram)
        {
            var speed = r.GetProperty("speed"); var modules = r.GetProperty("modules");
            Add(fields, StorageField.MemoryType, speed.ValueKind == JsonValueKind.Array && Number(speed[0]) is { } ddr ? "DDR" + ddr : null, url, now);
            Add(fields, StorageField.ReportedSpeedMhz, speed.ValueKind == JsonValueKind.Array ? Number(speed[1]) : Number(speed), url, now); // API.md says MHz; do not relabel MT/s.
            Add(fields, StorageField.ModuleCount, Number(modules[0]), url, now); Add(fields, StorageField.ModuleCapacityGb, Number(modules[1]), url, now);
            // Capacity arithmetic is permitted only from explicit module fields and labelled in Changes.
            if (modules[0].TryGetDecimal(out var q) && modules[1].TryGetDecimal(out var c)) Add(fields, StorageField.CapacityGb, (q * c).ToString(CultureInfo.InvariantCulture), url, now);
            Add(fields, StorageField.CasLatency, Number(r, "cas_latency"), url, now);
        }
        else
        {
            Add(fields, StorageField.CapacityGb, Number(r, "capacity"), url, now);
            Add(fields, StorageField.FormFactor, Text(r, "form_factor"), url, now);
            Interface(fields, Text(r, "interface"), kind, url, now);
            if (kind == HardwareKind.Hdd) { Add(fields, StorageField.Rpm, Number(r, "type"), url, now); Add(fields, StorageField.CacheMb, Number(r, "cache"), url, now); }
            // SSD 'cache' does not establish DRAM presence/type.
        }
        return new(id, kind, brand, name, [], fields, []);
    }
    private static StorageProduct BuildCores(JsonElement r, HardwareKind kind, StorageInput input, DateTimeOffset now)
    {
        var m = r.GetProperty("metadata"); var id = Text(r, "opendb_id")!; var fields = new List<StorageClaim>();
        var url = $"https://github.com/buildcores/buildcores-open-db/blob/{input.Revision}/open-db/{(kind == HardwareKind.Ram ? "RAM" : "Storage")}/{id}.json";
        var observed = now;
        DateTimeOffset? sourceVerifiedAt = DateTimeOffset.TryParse(Text(m, "last_manually_spec_verified_at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;
        Add(fields, StorageField.CapacityGb, Number(r, "capacity"), url, observed);
        Add(fields, StorageField.FormFactor, Text(r, "form_factor"), url, observed);
        if (kind == HardwareKind.Ram)
        {
            Add(fields, StorageField.MemoryType, Text(r, "ram_type"), url, observed);
            // Schema says MHz as well; preserve reported unit until upstream unit is verified.
            Add(fields, StorageField.ReportedSpeedMhz, Number(r, "speed"), url, observed);
            if (r.TryGetProperty("modules", out var modules)) { Add(fields, StorageField.ModuleCount, Number(modules, "quantity"), url, observed); Add(fields, StorageField.ModuleCapacityGb, Number(modules, "capacity_gb"), url, observed); }
            Add(fields, StorageField.CasLatency, Number(r, "cas_latency"), url, observed); Add(fields, StorageField.Voltage, Number(r, "voltage"), url, observed);
            Add(fields, StorageField.Ecc, Text(r, "ecc"), url, observed); Add(fields, StorageField.Registration, Text(r, "registered"), url, observed);
        }
        else
        {
            Interface(fields, Text(r, "interface"), kind, url, observed);
            if (kind == HardwareKind.Ssd && r.TryGetProperty("nvme", out var nvme) && nvme.ValueKind == JsonValueKind.True)
                Add(fields, StorageField.Protocol, "NVMe", url, observed);
            if (kind == HardwareKind.Hdd) Add(fields, StorageField.CacheMb, Number(r, "cache"), url, observed);
            // RPM, read/write etc. in product name are not structured fields and are never extracted.
        }
        var parts = m.TryGetProperty("part_numbers", out var p) && p.ValueKind == JsonValueKind.Array ? p.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() : [];
        var upstream = r.TryGetProperty("general_product_information", out var info) ? Text(info, "manufacturer_url") : null;
        return new(id, kind, Text(m, "manufacturer") ?? "", Text(m, "name") ?? "", parts, fields, [], upstream, sourceVerifiedAt);
    }
    private static void Interface(List<StorageClaim> fields, string? value, HardwareKind kind, string url, DateTimeOffset at)
    {
        if (value == null) return;
        var upper = value.ToUpperInvariant(); var bus = upper.Contains("SATA") ? "SATA" : upper.Contains("SAS") ? "SAS" : upper.Contains("PCIE") || upper.Contains("GEN") ? "PCIe" : null;
        Add(fields, StorageField.ConnectionBus, bus, url, at);
        if (kind == HardwareKind.Ssd)
        {
            if (upper.Contains("NVME")) Add(fields, StorageField.Protocol, "NVMe", url, at);
            var gen = Regex.Match(value, @"(?:PCIe\s*|Gen)([345])(?:\.0)?", RegexOptions.IgnoreCase);
            Add(fields, StorageField.PcieGeneration, gen.Success ? gen.Groups[1].Value : null, url, at);
        }
    }
    private static string BrandPrefix(string name)
    {
        string[] brands = ["Western Digital", "G.Skill", "Corsair", "Kingston", "Crucial", "Samsung", "Seagate", "SanDisk", "Intel", "ADATA", "Teamgroup", "Team", "Mushkin", "Patriot", "PNY", "Silicon Power", "Toshiba", "Hitachi", "HGST", "HP", "Gigabyte", "Lexar", "Transcend", "SK Hynix", "Sabrent", "OCZ"];
        return brands.FirstOrDefault(b => name.StartsWith(b + " ", StringComparison.OrdinalIgnoreCase)) ?? name.Split(' ')[0];
    }
    private static void Add(List<StorageClaim> list, StorageField field, string? value, string url, DateTimeOffset now)
    { if (value != null) list.Add(new(field, value, StorageSpecificationMatcher.Unit(field), url, now)); }
    private static string? Number(JsonElement r, string property) => r.TryGetProperty(property, out var v) ? Number(v) : null;
    private static string? Number(JsonElement v) => v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n) ? n.ToString(CultureInfo.InvariantCulture) :
        v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) ? n.ToString(CultureInfo.InvariantCulture) : null;
    private static string? Text(JsonElement r, string property) => r.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() :
        r.TryGetProperty(property, out v) && v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null;
    private static void RejectDuplicateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        { var names = new HashSet<string>(); foreach (var p in value.EnumerateObject()) { if (!names.Add(p.Name)) throw new InvalidDataException("Duplicate JSON property."); RejectDuplicateProperties(p.Value); } }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var e in value.EnumerateArray()) RejectDuplicateProperties(e);
    }
    private static IReadOnlyList<Dictionary<string, object?>> ParseDocyxCsv(string csv, string category, CancellationToken ct)
    {
        var records = CsvRecords(csv).GetEnumerator();
        string[] expected = category switch
        {
            "memory" => ["name", "price", "speed", "modules", "price_per_gb", "color", "first_word_latency", "cas_latency"],
            "internal-hard-drive" => ["name", "price", "capacity", "price_per_gb", "type", "cache", "form_factor", "interface"],
            "external-hard-drive" => ["name", "price", "type", "interface", "capacity", "price_per_gb", "color"],
            _ => throw new InvalidDataException("Unsupported docyx CSV category.")
        };
        using (records)
        {
            if (!records.MoveNext() || !records.Current.SequenceEqual(expected)) throw new InvalidDataException("Invalid docyx CSV headers.");
            var products = new List<Dictionary<string, object?>>();
            while (records.MoveNext())
            {
                ct.ThrowIfCancellationRequested(); var row = records.Current;
                if (row.Length != expected.Length) throw new InvalidDataException("Invalid docyx CSV column count.");
                var record = new Dictionary<string, object?>();
                for (var i = 0; i < expected.Length; i++)
                {
                    var value = row[i]; var key = expected[i]; object? parsed = value.Length == 0 ? null : value;
                    if (key is "speed" or "modules" && value.Contains(','))
                        parsed = value.Split(',').Select(v => decimal.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    else if (key is "price" or "capacity" or "price_per_gb" or "cache" or "first_word_latency" or "cas_latency" or "speed" || key == "type" && value != "SSD" && category == "internal-hard-drive")
                        parsed = value.Length == 0 ? null : decimal.Parse(value, CultureInfo.InvariantCulture);
                    record.Add(key, parsed);
                }
                products.Add(record);
            }
            return products;
        }
    }
    // Reviewed exchange CSV: one explicit field per row. CSV cannot set Verified or grant rights.
    private static IReadOnlyList<StorageProduct> ParseCsv(string csv)
    {
        var rows = CsvRecords(csv).ToArray();
        string[] headers = ["Id", "Kind", "Brand", "Model", "PartNumber", "Field", "Value", "Unit", "SourceUrl", "ObservedAt"];
        if (rows.Length == 0 || !rows[0].SequenceEqual(headers)) throw new InvalidDataException("Invalid reviewed CSV headers.");
        var products = new Dictionary<string, StorageProduct>();
        foreach (var row in rows.Skip(1))
        {
            if (row.Length != headers.Length || !Enum.TryParse<HardwareKind>(row[1], false, out var kind) || kind is not (HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd or HardwareKind.Usb) ||
                !Enum.TryParse<StorageField>(row[5], false, out var field) || !DateTimeOffset.TryParse(row[9], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at))
                throw new InvalidDataException("Invalid reviewed CSV row.");
            var claim = new StorageClaim(field, row[6], row[7].Length == 0 ? null : row[7], row[8], at);
            if (products.TryGetValue(row[0], out var old))
            {
                if (old.Kind != kind || old.Brand != row[2] || old.Model != row[3] || !old.PartNumbers.SequenceEqual(row[4].Length == 0 ? [] : new[] { row[4] }))
                    throw new InvalidDataException("CSV product identity changes between fields.");
                products[row[0]] = old with { Fields = old.Fields.Append(claim).ToArray() };
            }
            else products.Add(row[0], new(row[0], kind, row[2], row[3], row[4].Length == 0 ? [] : [row[4]], [claim], []));
        }
        return products.Values.ToArray();
    }
    private static IEnumerable<string[]> CsvRecords(string text)
    {
        var fields = new List<string>(); var value = new StringBuilder(); var quoted = false; var closed = false; var size = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i]; if (++size > 16384) throw new InvalidDataException("CSV record exceeds limit.");
            if (c == '"')
            {
                if (quoted && i + 1 < text.Length && text[i + 1] == '"') { value.Append('"'); i++; }
                else if (quoted) { quoted = false; closed = true; }
                else if (value.Length == 0 && !closed) quoted = true;
                else throw new InvalidDataException("Malformed CSV quote.");
            }
            else if (!quoted && (c == ',' || c is '\r' or '\n'))
            {
                fields.Add(value.ToString()); value.Clear(); closed = false;
                if (c != ',') { if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; yield return fields.ToArray(); fields.Clear(); size = 0; }
            }
            else { if (closed) throw new InvalidDataException("Characters after CSV closing quote."); value.Append(c); }
        }
        if (quoted) throw new InvalidDataException("Unterminated CSV field.");
        if (value.Length > 0 || fields.Count > 0) { fields.Add(value.ToString()); yield return fields.ToArray(); }
    }
}
