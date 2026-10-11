using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Services;

// Enable only after a separately approved migration; default keeps the existing SQL schema operational.
public sealed record HardwareExpansionOptions(bool ReadApprovedSchema = false);

public sealed class HardwareExpansionFactsProvider(PcBenchmarkDbContext db, HardwareExpansionOptions options) : ICompatibilityFactsProvider
{
    public async Task<CompatibilityFacts> ResolveAsync(BuildSelection selection, CancellationToken cancellationToken)
    {
        if (!options.ReadApprovedSchema) return new();
        var components = new[] { selection.Cpu, selection.Gpu, selection.Motherboard, selection.PowerSupply, selection.Case, selection.CpuCooler,
            selection.Ram, selection.Ssd }.OfType<Hardware>().Concat(selection.Rams).Concat(selection.Ssds).Concat(selection.Hdds).DistinctBy(h => h.Id).ToArray();
        var ids = components.Select(h => h.Id).ToArray();
        if (ids.Length == 0) return new();
        var observations = await db.HardwareSpecificationEvidence.AsNoTracking().Include(o => o.Source)
            .Where(o => ids.Contains(o.HardwareId)).ToListAsync(cancellationToken);
        var storageIds = components.Where(h => h.Kind is HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd).Select(h => h.Id).ToArray();
        if (storageIds.Length > 0)
        {
            var storage = await db.StorageFieldObservations.AsNoTracking().Include(o => o.Source)
                .Where(o => storageIds.Contains(o.HardwareId)).ToListAsync(cancellationToken);
            foreach (var row in storage)
            {
                var field = row.Field switch
                {
                    StorageField.MemoryType => "MemoryType", StorageField.ModuleCount => "ModuleCount", StorageField.CapacityGb => "CapacityGb",
                    StorageField.Protocol when row.Value == "NVMe" => "Connection",
                    StorageField.ConnectionBus when row.Value is "SATA" or "SAS" => "Connection", _ => null
                };
                if (field == null) continue;
                string json;
                if (field is "ModuleCount" or "CapacityGb")
                {
                    if (!int.TryParse(row.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) || number <= 0) continue;
                    json = JsonSerializer.Serialize(number);
                }
                else json = JsonSerializer.Serialize(row.Value);
                observations.Add(new() { HardwareId = row.HardwareId, SourceId = row.SourceId, Source = row.Source, ProductId = row.ProductId,
                    Field = field, ValueJson = json, SourceUrl = row.SourceUrl, ObservedAt = row.ObservedAt, Verified = row.Verified,
                    VerificationReference = row.VerificationReference, IdentityEvidence = row.IdentityEvidence });
            }
        }
        VerifiedValue<T>? Get<T>(Hardware? h, string field)
        {
            if (h == null) return null;
            var rows = observations.Where(o => o.HardwareId == h.Id && o.Field == field && o.Verified
                && HardwareExpansionRules.RightsApproved(o.Source) && HardwareExpansionRules.ValidEvidence(o)).ToArray();
            if (rows.Length == 0 || rows.Select(o => o.ValueJson).Distinct().Count() != 1) return null;
            var row = rows[0];
            try
            {
                var value = JsonSerializer.Deserialize<T>(row.ValueJson);
                return value == null ? null : new(value, row.SourceUrl, row.VerificationReference, row.ObservedAt);
            }
            catch (JsonException) { return null; }
        }
        var cpu = selection.Cpu; var gpu = selection.Gpu; var board = selection.Motherboard;
        var psu = selection.PowerSupply; var enclosure = selection.Case; var cooler = selection.CpuCooler;
        return new()
        {
            Cpu = cpu == null ? null : new(cpu.Id, Get<string>(cpu, "Socket"), Get<int>(cpu, "MaximumPowerWatts")),
            Gpu = gpu == null ? null : new(gpu.Id, Get<int>(gpu, "MaximumPowerWatts"), Get<int>(gpu, "LengthMm"), Get<int>(gpu, "HeightMm"), Get<int>(gpu, "Slots")),
            Board = board == null ? null : new(board.Id, Get<string>(board, "Socket"), Get<int[]>(board, "BiosSupportedCpuIds"),
                Get<string>(board, "MemoryType"), Get<int>(board, "MemorySlotCount"), Get<int>(board, "MaximumMemoryGb"),
                Get<string>(board, "FormFactor"), Get<string[]>(board, "StorageConnections"), Get<int>(board, "SataPortCount"), Get<int>(board, "NvmeSlotCount")),
            Ram = components.Where(h => h.Kind == HardwareKind.Ram).ToDictionary(h => h.Id, h => new RamCompatibilityFacts(h.Id,
                Get<string>(h, "MemoryType"), Get<int>(h, "ModuleCount"), Get<int>(h, "CapacityGb"))),
            Storage = components.Where(h => h.Kind is HardwareKind.Ssd or HardwareKind.Hdd).ToDictionary(h => h.Id,
                h => new StorageCompatibilityFacts(h.Id, Get<string>(h, "Connection"))),
            // OtherMaximumLoadWatts must be reviewed for this exact build, never taken from a PSU specification.
            Psu = psu == null ? null : new(Get<int>(psu, "ContinuousWatts"), null, psu.Id, Get<string>(psu, "FormFactor"), Get<int>(psu, "LengthMm")),
            Case = enclosure == null ? null : new(Get<string[]>(enclosure, "SupportedMotherboardFormFactors"), Get<int>(enclosure, "MaxGpuLengthMm"),
                Get<int>(enclosure, "MaxGpuHeightMm"), Get<int>(enclosure, "MaxGpuSlots"), Get<int>(enclosure, "MaxCpuCoolerHeightMm"), enclosure.Id,
                Get<string[]>(enclosure, "SupportedPsuFormFactors"), Get<int>(enclosure, "MaxPsuLengthMm")),
            Cooler = cooler == null ? null : new(cooler.Id, Get<string[]>(cooler, "SupportedSockets"), Get<int>(cooler, "HeightMm"))
        };
    }
}
