namespace PcBenchmark.Core.Models;

public sealed class BenchmarkSource
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string ReferenceUrl { get; set; }
}
public sealed class BenchmarkMetric
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string MeasurementType { get; set; }
    public string? Unit { get; set; }
    public HardwareKind HardwareKind { get; set; }
    public bool HigherIsBetter { get; set; }
}
public sealed class BenchmarkResult
{
    public long Id { get; set; }
    public int HardwareId { get; set; }
    public int SourceId { get; set; }
    public BenchmarkSource Source { get; set; } = null!;
    public int MetricId { get; set; }
    public BenchmarkMetric Metric { get; set; } = null!;
    public decimal Value { get; set; }
    public int? SampleCount { get; set; }
    public required string Scenario { get; set; }
    public required string MethodologyVersion { get; set; }
    public DateTimeOffset? MeasuredAt { get; set; }
    public DateTimeOffset? ObservedAt { get; set; }
    public int? Rank { get; set; }
    public bool IsComparable { get; set; } = true;
    public long? ExternalReferenceId { get; set; }
    public HardwareExternalReference? ExternalReference { get; set; }
    public long? ImportBatchId { get; set; }
    public BenchmarkImportBatch? ImportBatch { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// Editorially maintained popularity; never invented view counts.
public sealed class PopularComparison
{
    public int Id { get; set; }
    public int LeftHardwareId { get; set; }
    public Hardware Left { get; set; } = null!;
    public int RightHardwareId { get; set; }
    public Hardware Right { get; set; } = null!;
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; }
}
