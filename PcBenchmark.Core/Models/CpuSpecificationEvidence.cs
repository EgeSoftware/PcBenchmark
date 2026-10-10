namespace PcBenchmark.Core.Models;

// Analysis DTOs, deliberately not EF entities. No write/import command is exposed in stage 5A.
public enum CpuMatchStatus { ExactMatch, ReviewRequired, NotFound }
public enum CpuSegment { Unknown, Desktop, Mobile, Server, Embedded }
public enum CpuSourceAccess { Unknown, Restricted, WrittenPermission }
public enum CpuField
{
    Cores, Threads, BaseClockGhz, BoostClockGhz, Socket, TdpWatts,
    ProcessorBasePowerWatts, MaximumTurboPowerWatts,
    PerformanceCoreBaseClockGhz, EfficiencyCoreBaseClockGhz,
    L2CacheMb, L3CacheMb, SmartCacheMb, Family, Series, Generation, CodeName, Architecture, ManufacturingTechnology, ManufacturingTechnologyIoDie,
    MemoryTypes, PcieVersions, ReleaseDate
}
public enum CpuDatePrecision { Day, Month, Quarter, Year }

public sealed record CpuIdentity(int HardwareId, string Brand, string Model, IReadOnlyList<string> PartNumbers,
    CpuSegment Segment = CpuSegment.Unknown);

public sealed record CpuFieldEvidence(CpuField Field, string Value, string? Unit, string SourceLabel,
    string SourceUrl, DateTimeOffset ObservedAt, bool Verified, CpuDatePrecision? DatePrecision = null);

// CatalogModel is the full manufacturer model identity reviewed by a human, including every suffix.
// It is not an alias derived from partial substring or guessed model-name specifications.
public sealed record CpuProductEvidence(int HardwareId, string Brand, string CatalogModel, string ProductName,
    string ProductId, CpuSegment Segment, string SourceUrl, DateTimeOffset ObservedAt,
    bool PageReadConfirmed, bool IdentityVerified, string ReviewNote, IReadOnlyList<string> PartNumbers,
    CpuSourceAccess Access, string TermsUrl, IReadOnlyList<CpuFieldEvidence> Fields);

public sealed record CpuCompletedSearch(int HardwareId, string Note);
public sealed record CpuEvidenceManifest(IReadOnlyList<CpuProductEvidence> Products, IReadOnlyList<CpuCompletedSearch> CompletedSearches);
public sealed record CpuMatchDecision(CpuMatchStatus Status, string Reason);
public sealed record CpuFieldDifference(CpuField Field, string? CurrentValue, string ProposedValue,
    string Decision, CpuFieldEvidence Evidence);
public sealed record CpuAnalysisRow(CpuIdentity Hardware, CpuMatchStatus? Status, string Reason,
    string? SourceUrl, IReadOnlyList<CpuFieldDifference> Differences, IReadOnlyList<string> ValidationErrors,
    CpuProductEvidence? Evidence = null);
