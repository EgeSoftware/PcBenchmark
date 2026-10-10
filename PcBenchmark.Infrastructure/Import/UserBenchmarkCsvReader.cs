using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Infrastructure.Import;

public sealed record UserBenchmarkRow(HardwareKind Kind, string Brand, string Model, string? PartNumber,
    int? Rank, decimal Benchmark, int? Samples, string Url, string ProviderProductId, string IdentityKey,
    string Fingerprint);
public sealed record CsvReadRow(int Line, UserBenchmarkRow? Value, string? Error);

public static partial class HardwareNormalization
{
    public static string Clean(string value) => Whitespace().Replace(value.Normalize(NormalizationForm.FormC).Trim(), " ");
    public static string Brand(string value) => Clean(value).ToUpperInvariant() switch
    {
        "NVIDIA" => "Nvidia", "ASUS" => "Asus", "MSI" => "MSI", "AMD" => "AMD", "INTEL" => "Intel",
        "WD" or "WDC" => "WD", "SANDISK" => "SanDisk", "G.SKILL" => "G.SKILL",
        "ADATA" or "A-DATA" => "Adata", "KINGSTON" => "Kingston", "MUSHKIN" => "Mushkin",
        "TOSHIBA" => "Toshiba", "FUJITSU" => "Fujitsu", "HP" => "HP", "PQI" => "PQI",
        _ => Clean(value).ToUpperInvariant()
    };
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    public static string PartKey(string value) => string.Concat(Clean(value).EnumerateRunes().Where(r =>
        Rune.GetUnicodeCategory(r) != UnicodeCategory.Format).Select(r => r.ToString())).Trim().ToUpperInvariant();
    public static string Identity(HardwareKind kind, string brand, string model, string productId) =>
        Hash(string.Join('\u001f', kind, brand.ToUpperInvariant(), model.ToUpperInvariant(), productId));
    public static string ModelKey(HardwareKind kind, string brand, string model) =>
        string.Join('\u001f', kind, brand.ToUpperInvariant(), model.ToUpperInvariant());
    public static string Slug(UserBenchmarkRow row)
    {
        var text = NonSlug().Replace($"{row.Kind}-{row.Brand}-{row.Model}".ToLowerInvariant(), "-").Trim('-');
        return text.Length > 150 ? text[..150].TrimEnd('-') : text;
    }
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlug();
}

public sealed class PartNumberComparer : IEqualityComparer<string>
{
    public static PartNumberComparer Instance { get; } = new();
    public bool Equals(string? x, string? y) => x == null || y == null ? x == y
        : HardwareNormalization.PartKey(x) == HardwareNormalization.PartKey(y);
    public int GetHashCode(string value) => StringComparer.Ordinal.GetHashCode(HardwareNormalization.PartKey(value));
}

// Bounded, streaming CSV. UserBenchmark also uses literal inch marks in unquoted model fields.
// Numeric culture is explicit, never machine-dependent.
public sealed partial class UserBenchmarkCsvReader
{
    public static readonly string[] ExpectedHeaders = ["Type", "Part Number", "Brand", "Model", "Rank", "Benchmark", "Samples", "URL"];
    private readonly char delimiter;
    private readonly Encoding encoding;
    private readonly int preambleLength;
    public string EncodingName { get; }
    public bool HasBom => preambleLength > 0;
    public string Delimiter => delimiter.ToString();
    public IReadOnlyList<string> Headers { get; }

    private UserBenchmarkCsvReader(char delimiter, Encoding encoding, int preambleLength, string encodingName, string[] headers)
    { this.delimiter = delimiter; this.encoding = encoding; this.preambleLength = preambleLength; EncodingName = encodingName; Headers = headers; }

    public static async Task<UserBenchmarkCsvReader> CreateAsync(Stream stream, CancellationToken ct)
    {
        var bytes = new byte[4];
        stream.Position = 0;
        var n = await stream.ReadAsync(bytes, ct);
        Encoding encoding = new UTF8Encoding(false, true);
        var prefix = 0;
        var name = "UTF-8 (strict, no BOM)";
        if (n >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf)
        { prefix = 3; name = "UTF-8 BOM"; }
        else if (n >= 2 && bytes[0] == 0xff && bytes[1] == 0xfe)
        { encoding = new UnicodeEncoding(false, false, true); prefix = 2; name = "UTF-16 LE BOM"; }
        else if (n >= 2 && bytes[0] == 0xfe && bytes[1] == 0xff)
        { encoding = new UnicodeEncoding(true, false, true); prefix = 2; name = "UTF-16 BE BOM"; }
        stream.Position = prefix;
        using var reader = new StreamReader(stream, encoding, false, 4096, leaveOpen: true);
        var header = await reader.ReadLineAsync(ct) ?? throw new InvalidDataException("CSV has no header.");
        if (header.Length > 4096) throw new InvalidDataException("CSV header is too long.");
        foreach (var candidate in new[] { ',', ';', '\t' })
        {
            var headers = header.Split(candidate).Select(h => h.Trim().Trim('"')).ToArray();
            if (headers.Length == 8 && headers.Order().SequenceEqual(ExpectedHeaders.Order()))
                return new(candidate, encoding, prefix, name, headers);
        }
        throw new InvalidDataException("Expected exactly: " + string.Join(", ", ExpectedHeaders));
    }

    public async IAsyncEnumerable<CsvReadRow> ReadAsync(Stream stream, HardwareKind expectedKind,
        [EnumeratorCancellation] CancellationToken ct)
    {
        stream.Position = preambleLength;
        using var reader = new StreamReader(stream, encoding, false, 4096, leaveOpen: true);
        Dictionary<string, int>? headers = null;
        await foreach (var record in Records(reader, delimiter, ct))
        {
            if (headers is null)
            {
                if (record.Error != null || record.Fields.Length != 8
                    || !record.Fields.Order().SequenceEqual(ExpectedHeaders.Order()))
                    throw new InvalidDataException("Invalid CSV headers.");
                headers = record.Fields.Select((name, i) => (name, i)).ToDictionary(x => x.name, x => x.i);
                continue;
            }
            if (record.Error != null) { yield return new(record.Line, null, record.Error); continue; }
            if (record.Fields.Length != 8) { yield return new(record.Line, null, "Expected 8 fields."); continue; }
            UserBenchmarkRow? row = null;
            string? error = null;
            try { row = Validate(record.Fields, headers, expectedKind, delimiter); }
            catch (InvalidDataException ex) { error = ex.Message; }
            yield return new(record.Line, row, error);
        }
    }

    private static UserBenchmarkRow Validate(string[] fields, Dictionary<string, int> headers, HardwareKind expected, char delimiter)
    {
        string Field(string key) => HardwareNormalization.Clean(fields[headers[key]]);
        if (!Enum.TryParse<HardwareKind>(Field("Type"), true, out var kind) || !Enum.IsDefined(kind)
            || !kind.ToString().Equals(Field("Type"), StringComparison.OrdinalIgnoreCase)
            || kind == HardwareKind.Motherboard || kind != expected)
            throw new InvalidDataException("Missing, unknown or file-mismatched Type.");
        var brand = HardwareNormalization.Brand(Field("Brand"));
        var model = Field("Model");
        var part = Field("Part Number");
        if (brand.Length is 0 or > 100 || model.Length is 0 or > 160 || part.Length > 200)
            throw new InvalidDataException("Brand/Model is missing or a text field exceeds its maximum length.");
        if (part.Length > 0 && HardwareNormalization.PartKey(part).Length == 0)
            throw new InvalidDataException("Part Number contains only invisible formatting characters.");
        int? Number(string key)
        {
            var raw = Field(key);
            if (raw.Length == 0) return null;
            if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0)
                throw new InvalidDataException($"{key} must be a positive integer or empty.");
            return number;
        }
        var rank = Number("Rank");
        var samples = Number("Samples");
        var scoreText = Field("Benchmark");
        // Comma decimal is accepted only in semicolon/tab files, never as thousands grouping.
        var pattern = delimiter == ',' ? @"^\d+(\.\d{1,4})?$" : @"^\d+([.,]\d{1,4})?$";
        if (!Regex.IsMatch(scoreText, pattern, RegexOptions.CultureInvariant)
            || !decimal.TryParse(scoreText.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var score)
            || score > 99999999999999.9999m)
            throw new InvalidDataException("Invalid Benchmark; expected a nonnegative decimal with at most 4 decimal places.");
        var url = Field("URL");
        if (url.Length > 1000 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.Host != $"{kind.ToString().ToLowerInvariant()}.userbenchmark.com" || uri.UserInfo.Length != 0
            || !uri.IsDefaultPort || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("URL must be an HTTPS UserBenchmark URL for this hardware type.");
        var match = ProductId().Match(uri.AbsolutePath);
        if (!match.Success) throw new InvalidDataException("URL has no supported Rating/SpeedTest product ID.");
        var productId = $"{kind}:{match.Groups[1].Value.ToLowerInvariant()}:{match.Groups[2].Value}";
        if (productId.Length > 80) throw new InvalidDataException("Source product ID exceeds 80 characters.");
        var identity = HardwareNormalization.Identity(kind, brand, model, productId);
        var fingerprint = HardwareNormalization.Hash(string.Join('\u001f', identity, rank?.ToString(CultureInfo.InvariantCulture),
            score.ToString(CultureInfo.InvariantCulture), samples?.ToString(CultureInfo.InvariantCulture), url));
        return new(kind, brand, model, part.Length == 0 ? null : part, rank, score, samples, url, productId, identity, fingerprint);
    }

    private sealed record Record(int Line, string[] Fields, string? Error);
    private static async IAsyncEnumerable<Record> Records(StreamReader reader, char delimiter, [EnumeratorCancellation] CancellationToken ct)
    {
        var buffer = new char[4096];
        var field = new StringBuilder();
        var fields = new List<string>(8);
        var quoted = false;
        var closedQuote = false;
        var skipLf = false;
        var line = 1;
        var startLine = 1;
        var length = 0;
        string? error = null;
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), ct)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                ct.ThrowIfCancellationRequested();
                var c = buffer[i];
                if (skipLf && c == '\n') { skipLf = false; continue; }
                skipLf = false;
                if (++length > 16384) throw new InvalidDataException($"CSV record starting on line {startLine} exceeds 16384 characters.");
                if (c is '\r' or '\n')
                {
                    line++;
                    skipLf = c == '\r';
                    if (quoted) { field.Append('\n'); continue; }
                    fields.Add(field.ToString());
                    yield return new(startLine, fields.ToArray(), error);
                    fields.Clear(); field.Clear(); closedQuote = false; error = null; length = 0; startLine = line;
                }
                else if (quoted)
                {
                    if (c == '"') { quoted = false; closedQuote = true; }
                    else field.Append(c);
                }
                else if (closedQuote && c == '"') { field.Append('"'); quoted = true; closedQuote = false; }
                else if (c == delimiter)
                {
                    fields.Add(field.ToString()); field.Clear(); closedQuote = false;
                    if (fields.Count > 8) error = "Too many CSV fields.";
                }
                else if (c == '"' && field.Length == 0 && !closedQuote) quoted = true;
                else
                {
                    // Actual exports contain e.g. SM841 2.5" 7mm. Only an opening quote at the
                    // start of a field enables CSV quoting; an interior unquoted inch mark is literal.
                    if (closedQuote) error = "Unexpected character around a quoted CSV field.";
                    field.Append(c);
                }
            }
        }
        if (length > 0)
        {
            fields.Add(field.ToString());
            yield return new(startLine, fields.ToArray(), quoted ? "Unterminated quoted CSV field." : error);
        }
    }
    [GeneratedRegex(@"/(Rating|SpeedTest)/(\d+)(?:/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ProductId();
}
