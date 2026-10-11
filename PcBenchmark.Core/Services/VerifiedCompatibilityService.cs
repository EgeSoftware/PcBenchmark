namespace PcBenchmark.Core.Services;

// Only a reviewed provider may construct these facts. Existing nullable SQL columns are NOT implicitly trusted.
public sealed record VerifiedValue<T>(T Value, string SourceUrl, string VerificationReference, DateTimeOffset VerifiedAt)
{
    public bool Trusted => Value is not null && Uri.TryCreate(SourceUrl, UriKind.Absolute, out var url) && url.Scheme == "https"
        && string.IsNullOrEmpty(url.UserInfo) && !string.IsNullOrWhiteSpace(VerificationReference)
        && VerifiedAt > DateTimeOffset.UnixEpoch && VerifiedAt <= DateTimeOffset.UtcNow;
}
public sealed record CpuCompatibilityFacts(int HardwareId, VerifiedValue<string>? Socket = null,
    VerifiedValue<int>? MaximumPowerWatts = null);
public sealed record GpuCompatibilityFacts(int HardwareId, VerifiedValue<int>? MaximumPowerWatts = null,
    VerifiedValue<int>? LengthMm = null, VerifiedValue<int>? HeightMm = null, VerifiedValue<int>? Slots = null);
public sealed record RamCompatibilityFacts(int HardwareId, VerifiedValue<string>? Ddr = null,
    VerifiedValue<int>? Modules = null, VerifiedValue<int>? CapacityGb = null);
public sealed record StorageCompatibilityFacts(int HardwareId, VerifiedValue<string>? Connection = null);
public sealed record BoardCompatibilityFacts(int HardwareId, VerifiedValue<string>? Socket = null,
    VerifiedValue<int[]>? BiosSupportedCpuIds = null, VerifiedValue<string>? Ddr = null,
    VerifiedValue<int>? MemorySlots = null, VerifiedValue<int>? MaxMemoryGb = null,
    VerifiedValue<string>? FormFactor = null, VerifiedValue<string[]>? StorageConnections = null,
    VerifiedValue<int>? SataPorts = null, VerifiedValue<int>? NvmeSlots = null);
public sealed record PsuCompatibilityFacts(VerifiedValue<int>? ContinuousWatts, VerifiedValue<int>? OtherMaximumLoadWatts,
    int? HardwareId = null, VerifiedValue<string>? FormFactor = null, VerifiedValue<int>? LengthMm = null);
public sealed record CaseCompatibilityFacts(VerifiedValue<string[]>? BoardFormFactors = null,
    VerifiedValue<int>? MaxGpuLengthMm = null, VerifiedValue<int>? MaxGpuHeightMm = null,
    VerifiedValue<int>? MaxGpuSlots = null, VerifiedValue<int>? MaxCoolerHeightMm = null,
    int? HardwareId = null, VerifiedValue<string[]>? PsuFormFactors = null, VerifiedValue<int>? MaxPsuLengthMm = null);
public sealed record CoolerCompatibilityFacts(int HardwareId, VerifiedValue<string[]>? SupportedSockets = null,
    VerifiedValue<int>? HeightMm = null);
public sealed record CompatibilityFacts
{
    public CpuCompatibilityFacts? Cpu { get; init; }
    public GpuCompatibilityFacts? Gpu { get; init; }
    public BoardCompatibilityFacts? Board { get; init; }
    public IReadOnlyDictionary<int, RamCompatibilityFacts> Ram { get; init; } = new Dictionary<int, RamCompatibilityFacts>();
    public IReadOnlyDictionary<int, StorageCompatibilityFacts> Storage { get; init; } = new Dictionary<int, StorageCompatibilityFacts>();
    public PsuCompatibilityFacts? Psu { get; init; }
    public CaseCompatibilityFacts? Case { get; init; }
    public VerifiedValue<int>? CoolerHeightMm { get; init; }
    public CoolerCompatibilityFacts? Cooler { get; init; }
}

public sealed class VerifiedCompatibilityService : ICompatibilityService
{
    public Task<CompatibilityAssessment> AssessAsync(BuildSelection selection, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var f = selection.Facts;
        var cpu = f.Cpu?.HardwareId == selection.Cpu?.Id ? f.Cpu : null;
        var gpu = f.Gpu?.HardwareId == selection.Gpu?.Id ? f.Gpu : null;
        var board = f.Board?.HardwareId == selection.Motherboard?.Id ? f.Board : null;
        var psu = selection.PowerSupply == null ? f.Psu : f.Psu?.HardwareId == selection.PowerSupply.Id ? f.Psu : null;
        var enclosure = selection.Case == null ? f.Case : f.Case?.HardwareId == selection.Case.Id ? f.Case : null;
        var cooler = f.Cooler?.HardwareId == selection.CpuCooler?.Id ? f.Cooler : null;
        var coolerHeight = selection.CpuCooler == null ? f.CoolerHeightMm : cooler?.HeightMm;
        var ram = selection.Rams.Count > 0 ? selection.Rams : selection.Ram is { } singleRam ? [singleRam] : [];
        var storage = (selection.Ssds.Count > 0 ? selection.Ssds : selection.Ssd is { } singleSsd ? [singleSsd] : [])
            .Concat(selection.Hdds).ToArray();
        var checks = new List<CompatibilityCheck>();
        void Check(string key, bool selected, bool known, Func<bool> pass) => checks.Add(new(key,
            !selected ? CompatibilityStatus.NotEvaluated : !known ? CompatibilityStatus.Unknown
            : pass() ? CompatibilityStatus.Compatible : CompatibilityStatus.Incompatible));
        var cpuBoard = selection.Cpu != null && selection.Motherboard != null;
        Check("BuildCheckSocket", cpuBoard, Text(cpu?.Socket) && Text(board?.Socket), () => Same(cpu!.Socket!.Value, board!.Socket!.Value));
        Check("BuildCheckBios", cpuBoard, board?.BiosSupportedCpuIds is { Trusted: true } bios && bios.Value.Length > 0 && bios.Value.All(id => id > 0),
            () => board!.BiosSupportedCpuIds!.Value.Contains(selection.Cpu!.Id));
        var ramFacts = ram.Select(h => f.Ram.GetValueOrDefault(h.Id) is { } fact && fact.HardwareId == h.Id ? fact : null).ToArray();
        var ramBoard = ram.Count > 0 && selection.Motherboard != null;
        Check("BuildCheckDdr", ramBoard, Text(board?.Ddr) && ramFacts.All(r => Text(r?.Ddr)),
            () => ramFacts.All(r => Same(r!.Ddr!.Value, board!.Ddr!.Value)));
        Check("BuildCheckModules", ramBoard, Number(board?.MemorySlots) && ramFacts.All(r => Number(r?.Modules)),
            () => ramFacts.Sum(r => (long)r!.Modules!.Value) <= board!.MemorySlots!.Value);
        Check("BuildCheckCapacity", ramBoard, Number(board?.MaxMemoryGb) && ramFacts.All(r => Number(r?.CapacityGb)),
            () => ramFacts.Sum(r => (long)r!.CapacityGb!.Value) <= board!.MaxMemoryGb!.Value);
        // Maximum power facts are explicit. TDP, Processor Base Power and MTP are never substituted here.
        Check("BuildCheckPower", selection.Cpu != null && selection.Gpu != null && (selection.PowerSupply != null || psu != null),
            Number(cpu?.MaximumPowerWatts) && Number(gpu?.MaximumPowerWatts) && Number(psu?.ContinuousWatts)
            && psu?.OtherMaximumLoadWatts is { Trusted: true, Value: >= 0 },
            () => (long)cpu!.MaximumPowerWatts!.Value + gpu!.MaximumPowerWatts!.Value + psu!.OtherMaximumLoadWatts!.Value <= psu.ContinuousWatts!.Value);
        Check("BuildCheckBoardCase", selection.Motherboard != null && (selection.Case != null || enclosure != null),
            Text(board?.FormFactor) && TextArray(enclosure?.BoardFormFactors),
            () => enclosure!.BoardFormFactors!.Value.Any(v => Same(v, board!.FormFactor!.Value)));
        Check("BuildCheckGpuLength", selection.Gpu != null && (selection.Case != null || enclosure != null),
            Number(gpu?.LengthMm) && Number(enclosure?.MaxGpuLengthMm),
            () => gpu!.LengthMm!.Value <= enclosure!.MaxGpuLengthMm!.Value);
        Check("BuildCheckGpuCase", selection.Gpu != null && (selection.Case != null || enclosure != null),
            Number(gpu?.LengthMm) && Number(gpu?.HeightMm) && Number(gpu?.Slots)
            && Number(enclosure?.MaxGpuLengthMm) && Number(enclosure?.MaxGpuHeightMm) && Number(enclosure?.MaxGpuSlots),
            () => gpu!.LengthMm!.Value <= enclosure!.MaxGpuLengthMm!.Value && gpu.HeightMm!.Value <= enclosure.MaxGpuHeightMm!.Value
                && gpu.Slots!.Value <= enclosure.MaxGpuSlots!.Value);
        Check("BuildCheckCoolerCase", (selection.CpuCooler != null || coolerHeight != null) && (selection.Case != null || enclosure != null),
            Number(coolerHeight) && Number(enclosure?.MaxCoolerHeightMm),
            () => coolerHeight!.Value <= enclosure!.MaxCoolerHeightMm!.Value);
        Check("BuildCheckCoolerSocket", selection.Cpu != null && selection.CpuCooler != null,
            Text(cpu?.Socket) && TextArray(cooler?.SupportedSockets),
            () => cooler!.SupportedSockets!.Value.Any(s => Same(s, cpu!.Socket!.Value)));
        Check("BuildCheckPsuCase", selection.PowerSupply != null && selection.Case != null,
            Text(psu?.FormFactor) && Number(psu?.LengthMm) && TextArray(enclosure?.PsuFormFactors) && Number(enclosure?.MaxPsuLengthMm),
            () => enclosure!.PsuFormFactors!.Value.Any(s => Same(s, psu!.FormFactor!.Value)) && psu!.LengthMm!.Value <= enclosure.MaxPsuLengthMm!.Value);
        var diskFacts = storage.Select(h => f.Storage.GetValueOrDefault(h.Id) is { } fact && fact.HardwareId == h.Id ? fact : null).ToArray();
        var storageBoard = storage.Length > 0 && selection.Motherboard != null;
        var connectionsKnown = diskFacts.All(d => Text(d?.Connection)
            && (Same(d!.Connection!.Value, "SATA") || Same(d.Connection.Value, "NVMe")));
        Check("BuildCheckStorageConnection", storageBoard,
            connectionsKnown && TextArray(board?.StorageConnections),
            () => diskFacts.All(d => board!.StorageConnections!.Value.Any(v => Same(v, d!.Connection!.Value))));
        Check("BuildCheckStoragePorts", storageBoard, connectionsKnown && Number(board?.SataPorts, true) && Number(board?.NvmeSlots, true),
            () => diskFacts.Count(d => Same(d!.Connection!.Value, "SATA")) <= board!.SataPorts!.Value
                && diskFacts.Count(d => Same(d!.Connection!.Value, "NVMe")) <= board.NvmeSlots!.Value);
        var hasItems = selection.Cpu != null || selection.Gpu != null || selection.Motherboard != null || ram.Count > 0 || storage.Length > 0
            || selection.PowerSupply != null || selection.Case != null || selection.CpuCooler != null;
        // Even all evaluated rules passing is not a full certification of a build (e.g. PSU connectors and shared lanes).
        var status = !hasItems ? CompatibilityStatus.NotEvaluated : checks.Any(c => c.Status == CompatibilityStatus.Incompatible)
            ? CompatibilityStatus.Incompatible : CompatibilityStatus.Unknown;
        return Task.FromResult(new CompatibilityAssessment(status, checks));
    }
    private static bool Same(string a, string b) => Canonical(a) == Canonical(b);
    private static string Canonical(string value) => value.Trim().ToUpperInvariant() switch
    {
        "MICRO ATX" or "MICRO-ATX" or "MATX" => "MATX",
        "MINI ITX" or "MINI-ITX" or "ITX" => "ITX",
        var v when System.Text.RegularExpressions.Regex.IsMatch(v, "^LGA ?[0-9]+$") => v.Replace(" ", ""),
        var v => v
    };
    private static bool Text(VerifiedValue<string>? value) => value is { Trusted: true } && !string.IsNullOrWhiteSpace(value.Value);
    private static bool TextArray(VerifiedValue<string[]>? value) => value is { Trusted: true } && value.Value.Length > 0
        && value.Value.All(v => !string.IsNullOrWhiteSpace(v));
    private static bool Number(VerifiedValue<int>? value, bool zeroAllowed = false) => value is { Trusted: true } && (zeroAllowed ? value.Value >= 0 : value.Value > 0);
}
