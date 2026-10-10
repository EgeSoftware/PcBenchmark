namespace PcBenchmark.Core.Models;

// A provider product may represent a family; IdentityKey also includes brand and full model.
public sealed class HardwareExternalReference
{
    public long Id { get; set; }
    public int HardwareId { get; set; }
    public Hardware Hardware { get; set; } = null!;
    public int SourceId { get; set; }
    public BenchmarkSource Source { get; set; } = null!;
    public required string IdentityKey { get; set; }
    public required string ProviderProductId { get; set; }
    public required string NormalizedBrand { get; set; }
    public required string NormalizedModel { get; set; }
    public required string SourceUrl { get; set; }
    public required string LastFingerprint { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public List<HardwarePartNumber> PartNumbers { get; set; } = [];
}

public sealed class HardwarePartNumber
{
    public long Id { get; set; }
    public long ExternalReferenceId { get; set; }
    public HardwareExternalReference ExternalReference { get; set; } = null!;
    public required string Value { get; set; }
    public required string NormalizedValue { get; set; }
}

// One atomic chunk. Older BenchmarkResults remain immutable observations for update history.
public sealed class BenchmarkImportBatch
{
    public long Id { get; set; }
    public int SourceId { get; set; }
    public BenchmarkSource Source { get; set; } = null!;
    public required string FileName { get; set; }
    public required string FileSha256 { get; set; }
    public required string EncodingName { get; set; }
    public required string Delimiter { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public int FirstLine { get; set; }
    public int LastLine { get; set; }
    public int ChangedRows { get; set; }
}
