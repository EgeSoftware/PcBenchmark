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
public sealed record PsuCompatibilityFacts(VerifiedValue<int>? ContinuousWatts, VerifiedValue<int>? OtherMaximumLoadWatts);
public sealed record CaseCompatibilityFacts(VerifiedValue<string[]>? BoardFormFactors = null,
    VerifiedValue<int>? MaxGpuLengthMm = null, VerifiedValue<int>? MaxGpuHeightMm = null,
    VerifiedValue<int>? MaxGpuSlots = null, VerifiedValue<int>? MaxCoolerHeightMm = null);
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
        var ram = selection.Rams.Count > 0 ? selection.Rams : selection.Ram is { } singleRam ? [singleRam] : [];
        var storage = (selection.Ssds.Count > 0 ? selection.Ssds : selection.Ssd is { } singleSsd ? [singleSsd] : [])
            .Concat(selection.Hdds).ToArray();
        var checks = new List<CompatibilityCheck>();
        void Check(string key, bool selected, bool known, Func<bool> pass) => checks.Add(new(key,
            !selected ? CompatibilityStatus.NotEvaluated : !known ? CompatibilityStatus.Unknown
            : pass() ? CompatibilityStatus.Compatible : CompatibilityStatus.Incompatible));
        var cpuBoard = selection.Cpu != null && selection.Motherboard != null;
        Check("BuildCheckSocket", cpuBoard, Text(cpu?.Socket) && Text(board?.Socket), () => Same(cpu!.Socket!.Value, board!.Socket!.Value));
        Check("BuildCheckBios", cpuBoard, board?.BiosSupportedCpuIds is { Trusted: true },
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
        Check("BuildCheckPower", selection.Cpu != null && selection.Gpu != null && f.Psu != null,
            Number(cpu?.MaximumPowerWatts) && Number(gpu?.MaximumPowerWatts) && Number(f.Psu?.ContinuousWatts)
            && f.Psu?.OtherMaximumLoadWatts is { Trusted: true, Value: >= 0 },
            () => (long)cpu!.MaximumPowerWatts!.Value + gpu!.MaximumPowerWatts!.Value + f.Psu!.OtherMaximumLoadWatts!.Value <= f.Psu.ContinuousWatts!.Value);
        Check("BuildCheckBoardCase", selection.Motherboard != null && f.Case != null,
            Text(board?.FormFactor) && f.Case?.BoardFormFactors is { Trusted: true },
            () => f.Case!.BoardFormFactors!.Value.Any(v => Same(v, board!.FormFactor!.Value)));
        Check("BuildCheckGpuCase", selection.Gpu != null && f.Case != null,
            Number(gpu?.LengthMm) && Number(gpu?.HeightMm) && Number(gpu?.Slots)
            && Number(f.Case?.MaxGpuLengthMm) && Number(f.Case?.MaxGpuHeightMm) && Number(f.Case?.MaxGpuSlots),
            () => gpu!.LengthMm!.Value <= f.Case!.MaxGpuLengthMm!.Value && gpu.HeightMm!.Value <= f.Case.MaxGpuHeightMm!.Value
                && gpu.Slots!.Value <= f.Case.MaxGpuSlots!.Value);
        Check("BuildCheckCoolerCase", f.CoolerHeightMm != null && f.Case != null,
            Number(f.CoolerHeightMm) && Number(f.Case?.MaxCoolerHeightMm),
            () => f.CoolerHeightMm!.Value <= f.Case!.MaxCoolerHeightMm!.Value);
        var diskFacts = storage.Select(h => f.Storage.GetValueOrDefault(h.Id) is { } fact && fact.HardwareId == h.Id ? fact : null).ToArray();
        var storageBoard = storage.Length > 0 && selection.Motherboard != null;
        var connectionsKnown = diskFacts.All(d => Text(d?.Connection)
            && (Same(d!.Connection!.Value, "SATA") || Same(d.Connection.Value, "NVMe")));
        Check("BuildCheckStorageConnection", storageBoard,
            connectionsKnown && board?.StorageConnections is { Trusted: true },
            () => diskFacts.All(d => board!.StorageConnections!.Value.Any(v => Same(v, d!.Connection!.Value))));
        Check("BuildCheckStoragePorts", storageBoard, connectionsKnown && Number(board?.SataPorts, true) && Number(board?.NvmeSlots, true),
            () => diskFacts.Count(d => Same(d!.Connection!.Value, "SATA")) <= board!.SataPorts!.Value
                && diskFacts.Count(d => Same(d!.Connection!.Value, "NVMe")) <= board.NvmeSlots!.Value);
        var hasItems = selection.Cpu != null || selection.Gpu != null || selection.Motherboard != null || ram.Count > 0 || storage.Length > 0;
        // Even all evaluated rules passing is not a full certification of a build (e.g. PSU connectors and shared lanes).
        var status = !hasItems ? CompatibilityStatus.NotEvaluated : checks.Any(c => c.Status == CompatibilityStatus.Incompatible)
            ? CompatibilityStatus.Incompatible : CompatibilityStatus.Unknown;
        return Task.FromResult(new CompatibilityAssessment(status, checks));
    }
    private static bool Same(string a, string b) => a.Trim().Equals(b.Trim(), StringComparison.OrdinalIgnoreCase);
    private static bool Text(VerifiedValue<string>? value) => value is { Trusted: true } && !string.IsNullOrWhiteSpace(value.Value);
    private static bool Number(VerifiedValue<int>? value, bool zeroAllowed = false) => value is { Trusted: true } && (zeroAllowed ? value.Value >= 0 : value.Value > 0);
}
