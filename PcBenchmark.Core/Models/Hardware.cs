namespace PcBenchmark.Core.Models;

public enum HardwareKind { Cpu = 0, Gpu = 1, Ram = 2, Ssd = 3, Motherboard = 4, Hdd = 5, Usb = 6, PowerSupply = 7, Case = 8, CpuCooler = 9 }

public sealed class Manufacturer
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public sealed class Brand
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public sealed class Hardware
{
    public int Id { get; set; }
    public required string Model { get; set; }
    public required string Slug { get; set; }
    public HardwareKind Kind { get; set; }
    public int BrandId { get; set; }
    public Brand Brand { get; set; } = null!;
    public int? ManufacturerId { get; set; }
    public Manufacturer? Manufacturer { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public CpuSpecification? Cpu { get; set; }
    public GpuSpecification? Gpu { get; set; }
    public RamSpecification? Ram { get; set; }
    public SsdSpecification? Ssd { get; set; }
    public MotherboardSpecification? Motherboard { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public PowerSupplySpecification? PowerSupply { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public CaseSpecification? Case { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public CpuCoolerSpecification? CpuCooler { get; set; }
    public List<BenchmarkResult> Benchmarks { get; set; } = [];
    public List<HardwareTranslation> Translations { get; set; } = [];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public IReadOnlyList<StorageFieldObservation> StorageFields { get; set; } = [];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public HddSpecification? Hdd { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public UsbSpecification? Usb { get; set; }
}

public sealed class HardwareTranslation
{
    public int HardwareId { get; set; }
    public required string Culture { get; set; }
    public required string Description { get; set; }
}

// Unknown specifications stay null; zero never stands for missing data.
public sealed class CpuSpecification
{
    public int HardwareId { get; set; }
    public int? Cores { get; set; }
    public int? Threads { get; set; }
    public decimal? BaseClockGhz { get; set; }
    public decimal? BoostClockGhz { get; set; }
    public int? PowerWatts { get; set; }
    public string? Socket { get; set; }
}
public sealed class GpuSpecification
{
    public int HardwareId { get; set; }
    public int? VramGb { get; set; }
    public int? MemoryBusBits { get; set; }
    public string? MemoryType { get; set; }
    public int? PowerWatts { get; set; }
}
public sealed class RamSpecification
{
    public int HardwareId { get; set; }
    public int? CapacityGb { get; set; }
    public string? MemoryType { get; set; }
    public int? SpeedMtPerSecond { get; set; }
    public int? ModuleCount { get; set; }
}
public sealed class SsdSpecification
{
    public int HardwareId { get; set; }
    public int? CapacityGb { get; set; }
    public string? Interface { get; set; }
    public string? FormFactor { get; set; }
    public int? ReadMegabytesPerSecond { get; set; }
    public int? WriteMegabytesPerSecond { get; set; }
}
public sealed class MotherboardSpecification
{
    public int HardwareId { get; set; }
    public string? Socket { get; set; }
    public string? MemoryType { get; set; }
    public string? FormFactor { get; set; }
    public string? Chipset { get; set; }
    public int? MemorySlotCount { get; set; }
    public int? MaximumMemoryGb { get; set; }
    public int[]? SupportedMemorySpeeds { get; set; }
    public string? PcieVersion { get; set; }
    public int? M2SlotCount { get; set; }
    public int? SataPortCount { get; set; }
    public bool? WifiSupport { get; set; }
    public string? BiosCompatibilityInformation { get; set; }
}
