using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public enum CatalogAvailability { Available, NotConfigured, Unavailable }
public sealed record HardwareOption(int Id, string Slug, string Name, HardwareKind Kind);
public sealed record ComparisonLink(HardwareOption Left, HardwareOption Right);
public sealed record CatalogPage(CatalogAvailability Availability, IReadOnlyList<HardwareOption> Items);
public interface IHardwareCatalog
{
    Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, CancellationToken cancellationToken);
    Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken);
    Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken);
}

public sealed record BenchmarkComparison(BenchmarkResult Left, BenchmarkResult Right, decimal? ImprovementPercent);
public static class BenchmarkComparer
{
    public static IReadOnlyList<BenchmarkComparison> Compare(Hardware left, Hardware right)
    {
        if (left.Kind != right.Kind || left.Id == right.Id) return [];
        // Compare only matching source, metric, scenario and methodology, using latest measurements.
        var leftResults = Latest(left.Benchmarks);
        var rightResults = Latest(right.Benchmarks).ToDictionary(Key);
        return leftResults.Where(l => rightResults.ContainsKey(Key(l))).Select(l =>
        {
            var r = rightResults[Key(l)];
            decimal? difference = l.Value > 0 && r.Value > 0
                ? (l.Metric.HigherIsBetter ? (r.Value / l.Value - 1) : (l.Value / r.Value - 1)) * 100
                : null;
            return new BenchmarkComparison(l, r, difference);
        }).ToList();
    }
    private static (int, int, string, string) Key(BenchmarkResult r) => (r.SourceId, r.MetricId, r.Scenario, r.MethodologyVersion);
    private static IEnumerable<BenchmarkResult> Latest(IEnumerable<BenchmarkResult> results) =>
        results.GroupBy(Key).Select(g => g.OrderByDescending(r => r.MeasuredAt).ThenByDescending(r => r.UpdatedAt).First());
}

public sealed record BuildSelection(Hardware? Cpu, Hardware? Gpu, Hardware? Ram, Hardware? Ssd, Hardware? Motherboard);
public enum CompatibilityStatus { NotEvaluated }
public sealed record CompatibilityAssessment(CompatibilityStatus Status);
public interface ICompatibilityService
{
    Task<CompatibilityAssessment> AssessAsync(BuildSelection selection, CancellationToken cancellationToken);
}
public sealed class PlannedCompatibilityService : ICompatibilityService
{
    public Task<CompatibilityAssessment> AssessAsync(BuildSelection selection, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new CompatibilityAssessment(CompatibilityStatus.NotEvaluated));
    }
}

// A CSV or API adapter maps its payload to this contract; persistence does not know the provider.
public sealed record BenchmarkImportRow(string HardwareSlug, string MetricKey, string Scenario,
    string MethodologyVersion, decimal Value, int SampleCount, DateTimeOffset MeasuredAt);
public interface IBenchmarkImportReader
{
    string SourceName { get; }
    IAsyncEnumerable<BenchmarkImportRow> ReadAsync(Stream input, CancellationToken cancellationToken);
}
public sealed record ImportReport(int Inserted, int Updated);
public interface IBenchmarkImportService
{
    Task<ImportReport> ImportAsync(IBenchmarkImportReader reader, Stream input, CancellationToken cancellationToken);
}
