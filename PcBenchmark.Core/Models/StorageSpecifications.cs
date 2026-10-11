namespace PcBenchmark.Core.Models;

// Only verified structured claims may populate these nullable projections.
public sealed class HddSpecification
{
    public int HardwareId { get; set; }
    public int? CapacityGb { get; set; }
    public int? Rpm { get; set; }
    public string? ConnectionBus { get; set; }
    public int? CacheMb { get; set; }
    public string? FormFactor { get; set; }
    public int? ReadMegabytesPerSecond { get; set; }
    public int? WriteMegabytesPerSecond { get; set; }
    public string? RecordingTechnology { get; set; }
}
public sealed class UsbSpecification
{
    public int HardwareId { get; set; }
    public int? CapacityGb { get; set; }
    public string? UsbStandard { get; set; }
    public string? UsbStandardOriginal { get; set; }
    public string? Connector { get; set; }
    public int? ReadMegabytesPerSecond { get; set; }
    public int? WriteMegabytesPerSecond { get; set; }
    // Flash / ExternalSsd / ExternalHdd: describes the existing product; never changes Hardware.Kind.
    public string? DeviceClass { get; set; }
}
