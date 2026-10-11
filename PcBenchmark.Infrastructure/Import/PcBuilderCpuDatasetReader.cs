using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Infrastructure.Import;

// Local analysis DTOs, not EF entities or manufacturer-verified evidence.
public sealed record CpuDatasetProvenance(string SourceName, string RepositoryUrl, string CommitSha,
    string DatasetUrl, string DatasetSha256, string LicenseSha256, string ReadmeSha256,
    string LicenseUrl, string Attribution, string Changes, DateTimeOffset ReadAt);
public sealed record CpuDatasetProduct(string Id, string Brand, string Model, CpuSegment DeclaredSegment,
    string? Socket, IReadOnlyList<string> PartNumbers, DateOnly? LastVerified, string? UpstreamUrl,
    string RecordSha256, IReadOnlyList<CpuFieldEvidence> Fields, decimal? ReportedPowerWatts,
    IReadOnlyList<string> Issues);
public sealed record CpuDatasetSnapshot(CpuDatasetProvenance Provenance, int TotalHardware,
    IReadOnlyDictionary<string, int> CategoryCounts, IReadOnlyList<CpuDatasetProduct> Cpus,
    IReadOnlyDictionary<string, int> CpuBrands, IReadOnlyDictionary<string, int> PresentFields,
    IReadOnlyDictionary<string, int> VerificationDates, IReadOnlyList<string> MissingSourceIds);

public static class PcBuilderCpuDatasetReader
{
    public const string RepositoryUrl = "https://github.com/iBlessi/pc-builder-parts";
    public const string LicenseUrl = "https://creativecommons.org/licenses/by/4.0/";
    private static readonly string[] Categories = ["cpu", "gpu", "motherboard", "ram", "storage", "psu", "case"];
    public static async Task<CpuDatasetSnapshot> ReadAsync(string file, string commitSha, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!Regex.IsMatch(commitSha, "^[a-fA-F0-9]{40}$")) throw new InvalidDataException("A pinned 40-character Git commit is required.");
        file = Path.GetFullPath(file);
        var directory = Path.GetDirectoryName(file)!;
        var bytes = await ReadBoundedAsync(file, 8 * 1024 * 1024, ct);
        var licenseBytes = await ReadBoundedAsync(Path.Combine(directory, "LICENSE"), 64 * 1024, ct);
        var readmeBytes = await ReadBoundedAsync(Path.Combine(directory, "README.md"), 64 * 1024, ct);
        var license = System.Text.Encoding.UTF8.GetString(licenseBytes);
        var readme = System.Text.Encoding.UTF8.GetString(readmeBytes);
        // Check the declaration, never interpret this as clearance of upstream rights.
        if (!license.Contains("Attribution 4.0 International", StringComparison.Ordinal) ||
            !readme.Contains("desktop PC components", StringComparison.Ordinal))
            throw new InvalidDataException("Expected local licensing and desktop-scope documents are missing.");
        using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 32 });
        CheckDuplicateProperties(json.RootElement);
        var root = json.RootElement;
        var meta = root.GetProperty("_meta");
        if (Text(meta, "license") != "CC BY 4.0" || Text(meta, "license_url") != LicenseUrl)
            throw new InvalidDataException("Unexpected dataset license declaration.");
        var categories = Categories.ToDictionary(k => k, k => root.GetProperty(k).GetArrayLength());
        var cpus = root.GetProperty("cpu");
        if (cpus.GetArrayLength() > 1000) throw new InvalidDataException("CPU analysis input exceeds its record limit.");
        var datasetUrl = $"https://raw.githubusercontent.com/iBlessi/pc-builder-parts/{commitSha}/pc-builder-parts.json";
        var products = new List<CpuDatasetProduct>();
        var present = new Dictionary<string, int>();
        foreach (var row in cpus.EnumerateArray())
        {
            ct.ThrowIfCancellationRequested();
            var id = RequiredText(row, "id", 160); var brand = RequiredText(row, "vendor", 100); var model = RequiredText(row, "model", 160);
            if (brand is not ("Intel" or "AMD")) throw new InvalidDataException("Unsupported CPU brand; explicit adapter review required.");
            var issues = new List<string>(); var fields = new List<CpuFieldEvidence>();
            foreach (var property in row.EnumerateObject())
                if (property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) &&
                    !(property.Value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(property.Value.GetString())))
                    present[property.Name] = present.GetValueOrDefault(property.Name) + 1;
            var source = Text(row, "source");
            if (source != null && !HttpsUrl(source)) { issues.Add("Invalid upstream URL."); source = null; }
            var dateText = Text(row, "last_verified");
            DateOnly? verified = DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
            if (verified == null || verified > DateOnly.FromDateTime(now.UtcDateTime)) issues.Add("Missing, invalid or future last_verified date.");
            var labelUrl = source ?? datasetUrl;
            AddNumber("cores", CpuField.Cores, "count", integer: true);
            AddNumber("threads", CpuField.Threads, "count", integer: true);
            AddNumber("base_ghz", CpuField.BaseClockGhz, "GHz");
            AddNumber("boost_ghz", CpuField.BoostClockGhz, "GHz");
            var socket = Text(row, "socket");
            if (socket != null && socket.Length <= 40) fields.Add(Field(CpuField.Socket, socket, null, "socket"));
            else if (socket != null) issues.Add("Socket exceeds existing schema length.");
            var memory = Text(row, "ram_type");
            if (memory != null) fields.Add(Field(CpuField.MemoryTypes, memory, null, "ram_type"));
            // tdp_w has mixed AMD TDP / Intel base / Intel turbo semantics. Preserve only the raw claim.
            decimal? power = Numeric(row, "tdp_w", issues);
            var parts = new List<string>();
            if (row.TryGetProperty("part_numbers", out var partArray))
            {
                if (partArray.ValueKind != JsonValueKind.Array || partArray.GetArrayLength() > 100) throw new InvalidDataException("Invalid part number array.");
                foreach (var part in partArray.EnumerateArray())
                {
                    if (part.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(part.GetString()) || part.GetString()!.Length > 160)
                        throw new InvalidDataException("Invalid part number.");
                    parts.Add(part.GetString()!);
                }
            }
            var segment = CpuDatasetIdentity.Segment(model);
            if (segment == CpuSegment.Mobile) issues.Add("Mobile model contradicts the dataset desktop scope.");
            if (socket != null && socket is not ("AM5" or "LGA1700" or "LGA1851")) issues.Add("Unknown platform; explicit review required.");
            products.Add(new(id, brand, model, CpuSegment.Desktop, socket, parts, verified, source,
                Hash(System.Text.Encoding.UTF8.GetBytes(row.GetRawText())), fields, power, issues));

            CpuFieldEvidence Field(CpuField field, string value, string? unit, string sourceLabel) =>
                new(field, value, unit, sourceLabel, labelUrl, now, Verified: false);
            void AddNumber(string property, CpuField field, string unit, bool integer = false)
            {
                var value = Numeric(row, property, issues);
                if (value == null) return;
                if ((integer && (value != decimal.Truncate(value.Value) || value > int.MaxValue)) ||
                    (unit == "GHz" && (value >= 1000 || decimal.Round(value.Value, 3) != value)))
                { issues.Add($"{property}: existing schema range/precision exceeded."); return; }
                fields.Add(Field(field, value.Value.ToString(CultureInfo.InvariantCulture), unit, property));
            }
        }
        if (products.GroupBy(p => p.Id).Any(g => g.Count() > 1)) throw new InvalidDataException("Duplicate source CPU identifiers.");
        return new(new("TechFuelHQ PC Builder Parts Dataset", RepositoryUrl, commitSha.ToLowerInvariant(), datasetUrl,
            Hash(bytes), Hash(licenseBytes), Hash(readmeBytes), LicenseUrl,
            "TechFuelHQ PC Builder Parts Dataset (CC BY 4.0). https://techfuelhq.com/tools/pc-builder/",
            "CPU-only projection; field-name mapping; identity matching; unverified claims retained; no inferred values; tdp_w excluded from PowerWatts; no SQL import.", now),
            categories.Values.Sum(), categories, products, products.GroupBy(p => p.Brand).ToDictionary(g => g.Key, g => g.Count()),
            present, products.GroupBy(p => p.LastVerified?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Missing").ToDictionary(g => g.Key, g => g.Count()),
            products.Where(p => p.UpstreamUrl == null).Select(p => p.Id).ToArray());
    }

    private static decimal? Numeric(JsonElement row, string name, List<string> issues)
    {
        if (!row.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number) || number <= 0)
        { issues.Add($"{name}: invalid positive number."); return null; }
        return number;
    }
    private static string? Text(JsonElement row, string name) => row.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;
    private static string RequiredText(JsonElement row, string name, int length)
    {
        var text = Text(row, name);
        if (text == null || text.Length > length || text.Any(char.IsControl)) throw new InvalidDataException($"Invalid CPU {name}.");
        return text;
    }
    private static bool HttpsUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.IsDefaultPort && value.Length <= 1000;
    private static async Task<byte[]> ReadBoundedAsync(string path, int limit, CancellationToken ct)
    {
        if (!File.Exists(path) || new FileInfo(path).Length > limit) throw new InvalidDataException("Local dataset/document missing or oversized.");
        var bytes = await File.ReadAllBytesAsync(path, ct);
        if (bytes.Length > limit) throw new InvalidDataException("Input exceeds analysis size limit.");
        return bytes;
    }
    private static void CheckDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            { if (!names.Add(property.Name)) throw new InvalidDataException("Duplicate JSON property."); CheckDuplicateProperties(property.Value); }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var child in element.EnumerateArray()) CheckDuplicateProperties(child);
    }
    private static string Hash(byte[] value) => Convert.ToHexString(SHA256.HashData(value));
}

public static class CpuDatasetIdentity
{
    // Used only to reject conflicting platforms or suggest review, never to create specifications.
    public static CpuSegment Segment(string model) => Regex.IsMatch(model, @"\b(mobile|laptop|notebook)\b|\b\d{3,5}(U|H|HQ|HK|HX|HS|M|Y)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        ? CpuSegment.Mobile : CpuSegment.Unknown;
    public static string? ModelNumber(string model) => Regex.Match(model, @"\b\d{4,5}", RegexOptions.CultureInvariant) is { Success: true } match ? match.Value : null;
    public static string FamilyKey(string model)
    {
        var family = Regex.Match(model, @"^(Ryzen\s+[3579]|Core\s+(?:i[3579]|Ultra\s+[3579]))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return PcBenchmark.Core.Services.CpuSpecificationMatcher.ModelKey(family.Success ? family.Value : Regex.Match(model, @"^[^\d]+", RegexOptions.CultureInvariant).Value);
    }
}
