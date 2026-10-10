using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public sealed record CsvImportOptions(string InputDirectory, bool DryRun = true, int BatchSize = 200,
    bool ConfirmImport = false, bool PublishReviewed = false, IReadOnlySet<string>? ReviewedIdentityKeys = null);

public sealed record CsvFileInspection(string FileName, HardwareKind Kind, int Rows, string Encoding,
    bool HasBom, string Delimiter, IReadOnlyList<string> Headers, string Sha256);

public sealed record CsvRowReport(string FileName, int Line, string Status, string? IdentityKey,
    string? ProviderProductId, string? Slug, int? HardwareId, string? PartNumber, string? Message);
public sealed record CsvDatabaseIndex(string Table, string Name, bool Unique, string? Filter);

public sealed class CsvImportReport
{
    public bool DryRun { get; init; }
    public bool SchemaReady { get; set; }
    public string DatabaseBaseline { get; set; } = "Unavailable";
    public Dictionary<string, int> BaselineCounts { get; } = [];
    public List<CsvDatabaseIndex> DatabaseIndexes { get; } = [];
    public List<CsvFileInspection> Files { get; } = [];
    public int TotalRows { get; set; }
    public int NewHardware { get; set; }
    public int UpdatedHardware { get; set; }
    public int UnchangedRows { get; set; }
    public int DuplicateRows { get; set; }
    public int InvalidRows { get; set; }
    public int ReviewRows { get; set; }
    public int SlugCollisions { get; set; }
    public int CommittedBatches { get; set; }
    public int FailedBatches { get; set; }
    public int CandidateIdentities { get; set; }
    public Dictionary<HardwareKind, int> RowsByKind { get; } = [];
}

// The sink streams detailed provenance; a large CSV never needs a list of all report rows.
public interface ICsvImportReportSink
{
    ValueTask WriteAsync(CsvRowReport row, CancellationToken cancellationToken);
}

public interface IHardwareCsvImportService
{
    Task<CsvImportReport> RunAsync(CsvImportOptions options, ICsvImportReportSink sink, CancellationToken cancellationToken);
}
