namespace PcBenchmark.Core.Models;

public enum StorageMatchStatus { ExactMatch, ReviewRequired, NotFound }
public enum StorageField
{
    CapacityGb, MemoryType, SpeedMtPerSecond, ReportedSpeedMhz, ModuleCount, ModuleCapacityGb,
    CasLatency, Voltage, FormFactor, Ecc, Registration, ConnectionBus, Protocol, PcieGeneration,
    ReadMegabytesPerSecond, WriteMegabytesPerSecond, Tbw, RandomReadIops, RandomWriteIops,
    DramCache, Rpm, CacheMb, RecordingTechnology, UsbStandard, UsbStandardOriginal, Connector, DeviceClass
}
public sealed record StorageIdentity(int HardwareId, HardwareKind Kind, string Brand, string Model,
    IReadOnlyList<string> PartNumbers, IReadOnlyDictionary<StorageField, string> KnownFields);
public sealed record StorageClaim(StorageField Field, string Value, string? Unit, string SourceUrl,
    DateTimeOffset ObservedAt, bool Verified = false, string? VerificationReference = null);
public sealed record StorageProduct(string Id, HardwareKind Kind, string Brand, string Model,
    IReadOnlyList<string> PartNumbers, IReadOnlyList<StorageClaim> Fields, IReadOnlyList<string> Issues,
    string? UpstreamUrl = null, DateTimeOffset? SourceVerifiedAt = null);
public sealed record StorageDataset(string SourceKey, string Name, string RepositoryUrl, string License,
    string LicenseUrl, string Revision, string DatasetSha256, string Attribution, string Changes,
    DateTimeOffset ObservedAt, bool ImportAllowed, string RightsStatus, int TotalRecords,
    int ExcludedRecords, IReadOnlyList<StorageProduct> Products);
public sealed record StorageMatch(StorageIdentity Hardware, string SourceKey, StorageMatchStatus Status,
    string Reason, IReadOnlyList<string> CandidateIds, IReadOnlyList<StorageClaim> PotentialFields,
    IReadOnlyList<string> Errors);

// Persisted permission is reviewed separately. A downloaded JSON cannot authorize itself.
public sealed class SpecificationDataSource
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public required string Name { get; set; }
    public required string SourceUrl { get; set; }
    public required string License { get; set; }
    public required string LicenseUrl { get; set; }
    public required string Revision { get; set; }
    public required string DatasetSha256 { get; set; }
    public required string Attribution { get; set; }
    public required string Changes { get; set; }
    public bool ImportAllowed { get; set; }
    public bool CommercialReuseVerified { get; set; }
    public bool UpstreamRightsVerified { get; set; }
    public string? PermissionReference { get; set; }
    public DateTimeOffset? RightsReviewedAt { get; set; }
}
public sealed class StorageFieldObservation
{
    public long Id { get; set; }
    public int HardwareId { get; set; }
    public int SourceId { get; set; }
    public SpecificationDataSource Source { get; set; } = null!;
    public required string ProductId { get; set; }
    public StorageField Field { get; set; }
    public required string Value { get; set; }
    public string? Unit { get; set; }
    public required string SourceUrl { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public bool Verified { get; set; }
    public required string VerificationReference { get; set; }
    public required string IdentityEvidence { get; set; }
}
