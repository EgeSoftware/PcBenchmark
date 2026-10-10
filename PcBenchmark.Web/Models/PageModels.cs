using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;

namespace PcBenchmark.Web.Models;

public sealed record HomePage(IReadOnlyList<ComparisonLink> Popular);
public sealed record CatalogView(HardwareKind Kind, string? Query, CatalogPage Catalog, CatalogQuery? Request = null);
public sealed record ComparePage(HardwareKind Kind, CatalogPage Catalog, Hardware? Left, Hardware? Right,
    IReadOnlyList<BenchmarkComparison> Benchmarks, string? Search = null);
public sealed record ComparisonColumn(Hardware? Hardware, HardwareKind Kind);
public sealed record DetailPage(Hardware Hardware, IReadOnlyList<HardwareOption> Alternatives);
public sealed class BuildForm
{
    public string? Cpu { get; set; }
    public string? Gpu { get; set; }
    public string? Ram { get; set; }
    public string? Ssd { get; set; }
    public string? Motherboard { get; set; }
}
public sealed record BuilderPage(BuildForm Form, IReadOnlyDictionary<HardwareKind, CatalogPage> Catalogs,
    CompatibilityAssessment? Assessment);
public sealed record ErrorPage(int StatusCode, string TraceId);
