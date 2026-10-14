using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public enum CatalogAvailability { Available, NotConfigured, Unavailable }

public sealed record CatalogBenchmark(
    decimal Value,
    int? Rank,
    int? Samples,
    string SourceName,
    string SourceUrl,
    string? Unit);

public sealed record HardwareOption(
    int Id,
    string Slug,
    string Name,
    HardwareKind Kind,
    CatalogBenchmark? Benchmark = null);

public sealed record ComparisonLink(HardwareOption Left, HardwareOption Right);
public sealed record CatalogBrand(int Id, string Name, int Count);
public sealed record CatalogCoreCount(int Cores, int Count);
public sealed record CatalogSocket(string Name, int Count);

public static class CatalogSort
{
    public static readonly IReadOnlyList<string> Keys =
        Array.AsReadOnly(new[]
        {
            "az", "za", "score-desc", "score-asc", "rank", "samples"
        });

    public static bool IsValid(string? value) =>
        value != null && Keys.Contains(value);
}

public sealed record CatalogQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 24,
    IReadOnlyCollection<int>? BrandIds = null,
    string Sort = "az",
    IReadOnlyCollection<int>? CoreCounts = null,
    IReadOnlyCollection<string>? Sockets = null,
    IReadOnlyCollection<string>? ClockRanges = null,
    IReadOnlyDictionary<string, IReadOnlyCollection<string>>? NameFilters = null)
{
    public static readonly IReadOnlySet<string> ValidNameFilterKeys =
    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ramBrand", "ramType", "ramFormFactor", "ramFrequency", "ramCasLatency",
        "ssdBrand", "ssdFeature", "ssdCapacity", "ssdInterface", "ssdReadSpeed", "ssdWriteSpeed", "ssdCache", "ssdDriveInterface",
        "hddBrand", "hddFeature", "hddSize", "hddCapacity", "hddWriteSpeed", "hddType", "hddReadSpeed", "hddInterface", "hddRotationSpeed", "hddCache", "hddCooling",
        "usbBrand", "usbFeature", "usbCapacity", "usbConnectionType", "usbWriteSpeed", "usbReadSpeed",
        "gpuManufacturer"
    };

    public static readonly IReadOnlySet<string> ValidClockRanges =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "1-1.59",
            "1.60-1.79",
            "1.80-1.99",
            "2.00-2.49",
            "2.50-2.99",
            "3.00-3.49",
            "3.50-3.99",
            "4.0+"
        };

    public CatalogQuery Normalize()
    {
        var text = Search == null
            ? null
            : new string(Search.Trim()
                .Where(c => !char.IsControl(c)
                    && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                        != System.Globalization.UnicodeCategory.Format)
                .Take(100)
                .ToArray()).Trim();

        return this with
        {
            Search = string.IsNullOrEmpty(text) ? null : text,
            Page = Math.Clamp(Page, 1, 10000),
            PageSize = Math.Clamp(PageSize, 1, 100),
            BrandIds = BrandIds?
                .Where(id => id > 0)
                .Distinct()
                .ToArray(),
            CoreCounts = CoreCounts?
                .Where(count => count > 0)
                .Distinct()
                .ToArray(),
            Sockets = Sockets?
                .Where(socket => !string.IsNullOrWhiteSpace(socket))
                .Select(socket => socket.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            ClockRanges = ClockRanges?
                .Where(ValidClockRanges.Contains)
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            NameFilters = NameFilters?
                .Where(pair => ValidNameFilterKeys.Contains(pair.Key))
                .Select(pair => new KeyValuePair<string, IReadOnlyCollection<string>>(
                    pair.Key,
                    pair.Value
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Select(value => value.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(30)
                        .ToArray()))
                .Where(pair => pair.Value.Count > 0)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
            Sort = CatalogSort.IsValid(Sort) ? Sort : "az"
        };
    }
}

public sealed record CatalogPage(
    CatalogAvailability Availability,
    IReadOnlyList<HardwareOption> Items,
    int TotalCount = 0,
    int Page = 1,
    int PageSize = 24,
    IReadOnlyList<CatalogBrand>? Brands = null,
    IReadOnlyList<CatalogCoreCount>? CoreCounts = null,
    IReadOnlyList<CatalogSocket>? Sockets = null)
{
    public int TotalPages =>
        (int)Math.Ceiling((double)Math.Max(TotalCount, Items.Count) / PageSize);
}

public interface IHardwareCatalog
{
    Task<CatalogPage> SearchAsync(
        HardwareKind kind,
        string? query,
        CancellationToken cancellationToken);

    Task<CatalogPage> SearchPageAsync(
        HardwareKind kind,
        CatalogQuery query,
        CancellationToken cancellationToken) =>
        SearchAsync(kind, query.Search, cancellationToken);

    Task<CatalogPage> SearchAsync(
        HardwareKind kind,
        string? query,
        IReadOnlyCollection<string>? brands,
        CancellationToken cancellationToken);

    Task<Hardware?> FindAsync(
        HardwareKind kind,
        string slug,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Hardware>> ResolveBuilderAsync(
        IReadOnlyCollection<int> ids,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Hardware>>([]);

    Task<IReadOnlyList<ComparisonLink>> PopularAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Hardware>> IndexableAsync(
        CancellationToken cancellationToken);
}

public sealed record BenchmarkComparison(
    BenchmarkResult Left,
    BenchmarkResult Right,
    decimal? ImprovementPercent);

public static class BenchmarkComparer
{
    public static IReadOnlyList<BenchmarkComparison> Compare(
        Hardware left,
        Hardware right)
    {
        if (left.Kind != right.Kind || left.Id == right.Id)
            return [];

        var leftResults = Latest(left.Benchmarks.Where(r =>
            r.HardwareId == left.Id &&
            r.Metric.HardwareKind == left.Kind));

        var rightResults = Latest(right.Benchmarks.Where(r =>
                r.HardwareId == right.Id &&
                r.Metric.HardwareKind == right.Kind))
            .ToDictionary(Key);

        return leftResults
            .Where(l => rightResults.TryGetValue(Key(l), out var r)
                && l.Metric.Unit == r.Metric.Unit
                && l.Metric.MeasurementType == r.Metric.MeasurementType
                && l.Metric.HigherIsBetter == r.Metric.HigherIsBetter)
            .Select(l =>
            {
                var r = rightResults[Key(l)];

                decimal? difference = l.Value > 0 && r.Value > 0
                    ? (l.Metric.HigherIsBetter
                        ? (r.Value / l.Value - 1)
                        : (l.Value / r.Value - 1)) * 100
                    : null;

                return new BenchmarkComparison(l, r, difference);
            })
            .ToList();
    }

    private static (int, int, string, string) Key(BenchmarkResult result) =>
        (result.SourceId, result.MetricId, result.Scenario, result.MethodologyVersion);

    private static IEnumerable<BenchmarkResult> Latest(
        IEnumerable<BenchmarkResult> results) =>
        results
            .Where(r => r.IsComparable
                && r.MeasuredAt != null
                && !string.IsNullOrWhiteSpace(r.Metric.Unit)
                && r.SourceId > 0
                && r.MetricId > 0
                && !string.IsNullOrWhiteSpace(r.Scenario)
                && !string.IsNullOrWhiteSpace(r.MethodologyVersion))
            .GroupBy(Key)
            .Select(group => group
                .OrderByDescending(r => r.MeasuredAt)
                .ThenByDescending(r => r.UpdatedAt)
                .First());
}

public sealed record BuildSelection(
    Hardware? Cpu,
    Hardware? Gpu,
    Hardware? Ram,
    Hardware? Ssd,
    Hardware? Motherboard)
{
    public Hardware? PowerSupply { get; init; }
    public Hardware? Case { get; init; }
    public Hardware? CpuCooler { get; init; }
    public IReadOnlyList<Hardware> Rams { get; init; } = [];
    public IReadOnlyList<Hardware> Ssds { get; init; } = [];
    public IReadOnlyList<Hardware> Hdds { get; init; } = [];
    public CompatibilityFacts Facts { get; init; } = new();
}

public interface ICompatibilityFactsProvider
{
    Task<CompatibilityFacts> ResolveAsync(
        BuildSelection selection,
        CancellationToken cancellationToken);
}

public enum CompatibilityStatus
{
    NotEvaluated,
    Unknown,
    Compatible,
    Incompatible
}

public sealed record CompatibilityCheck(
    string Key,
    CompatibilityStatus Status);

public sealed record CompatibilityAssessment(
    CompatibilityStatus Status,
    IReadOnlyList<CompatibilityCheck>? Checks = null);

public interface ICompatibilityService
{
    Task<CompatibilityAssessment> AssessAsync(
        BuildSelection selection,
        CancellationToken cancellationToken);
}

public sealed class PlannedCompatibilityService : ICompatibilityService
{
    public Task<CompatibilityAssessment> AssessAsync(
        BuildSelection selection,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(
            new CompatibilityAssessment(CompatibilityStatus.NotEvaluated));
    }
}

// A CSV or API adapter maps its payload to this contract;
// persistence does not know the provider.
public sealed record BenchmarkImportRow(
    string HardwareSlug,
    string MetricKey,
    string Scenario,
    string MethodologyVersion,
    decimal Value,
    int SampleCount,
    DateTimeOffset MeasuredAt);

public interface IBenchmarkImportReader
{
    string SourceName { get; }

    IAsyncEnumerable<BenchmarkImportRow> ReadAsync(
        Stream input,
        CancellationToken cancellationToken);
}

public sealed record ImportReport(int Inserted, int Updated);

public interface IBenchmarkImportService
{
    Task<ImportReport> ImportAsync(
        IBenchmarkImportReader reader,
        Stream input,
        CancellationToken cancellationToken);
}