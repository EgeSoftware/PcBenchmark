namespace PcBenchmark.Core.Models;

public sealed class PowerSupplySpecification
{
    public int HardwareId { get; set; }
    public int? RatedPowerWatts { get; set; }
    public string? EfficiencyCertification { get; set; }
    public string? FormFactor { get; set; }
    public string? Modularity { get; set; }
    public int? PcieConnectorCount { get; set; }
    public bool? Pcie12VhpwrSupport { get; set; }
    public string? AtxVersion { get; set; }
    public int? LengthMm { get; set; }
}
public sealed class CaseSpecification
{
    public int HardwareId { get; set; }
    public string[]? SupportedMotherboardFormFactors { get; set; }
    public int? MaxGpuLengthMm { get; set; }
    public int? MaxCpuCoolerHeightMm { get; set; }
    public string[]? SupportedPsuFormFactors { get; set; }
    public int? MaxPsuLengthMm { get; set; }
    public string[]? RadiatorSupport { get; set; }
    public int? DriveBays25 { get; set; }
    public int? DriveBays35 { get; set; }
}
public sealed class CpuCoolerSpecification
{
    public int HardwareId { get; set; }
    public string? CoolerType { get; set; }
    public string[]? SupportedSockets { get; set; }
    public int? HeightMm { get; set; }
    public int? RadiatorSizeMm { get; set; }
    public int? FanSizeMm { get; set; }
    public int? FanCount { get; set; }
    public decimal? NoiseLevelDb { get; set; }
}

// Field values are JSON scalars/arrays. Dataset claims cannot authorize their own reuse or verification.
public sealed class HardwareSpecificationEvidence
{
    public long Id { get; set; }
    public int HardwareId { get; set; }
    public int SourceId { get; set; }
    public SpecificationDataSource Source { get; set; } = null!;
    public required string ProductId { get; set; }
    public required string Field { get; set; }
    public required string ValueJson { get; set; }
    public required string SourceUrl { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public bool Verified { get; set; }
    public required string VerificationReference { get; set; }
    public required string IdentityEvidence { get; set; }
}

// Specification sources are independent of benchmark sources: no synthetic benchmark/source is needed.
public sealed class HardwareSpecificationProductReference
{
    public long Id { get; set; }
    public int HardwareId { get; set; }
    public int SourceId { get; set; }
    public SpecificationDataSource Source { get; set; } = null!;
    public required string ProductId { get; set; }
    public required string NormalizedBrand { get; set; }
    public required string NormalizedModel { get; set; }
    public string? Variant { get; set; }
    public string[] PartNumbers { get; set; } = [];
}
