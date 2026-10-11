using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Services;

public sealed record CpuDatabaseAudit(int HardwareCount, int BenchmarkCount, int PublishedCount,
    int CpuSpecificationCount, string HardwareSha256, string BenchmarksSha256);
public sealed record CpuSpecificationDryRunReport(DateTimeOffset ObservedAt, CpuDatabaseAudit Before, CpuDatabaseAudit After,
    bool DatabaseUnchanged, int TotalCpus, IReadOnlyDictionary<string, int> Brands,
    int SourceFound, int ExactMatch, int ReviewRequired, int NotFound, int NotAssessed,
    IReadOnlyDictionary<string, int> MissingExistingFields, IReadOnlyList<string> NotRepresentedInSchema,
    IReadOnlyList<CpuAnalysisRow> Rows, IReadOnlyList<int> UnknownManifestHardwareIds,
    string Mode = "ReadOnlyAnalysis", int SavedRows = 0, bool ImportSupported = false);

// No SaveChanges, ExecuteUpdate, migration or HTTP client. Consumes manually reviewed local evidence only.
public sealed partial class CpuSpecificationAnalysis(PcBenchmarkDbContext db, TimeProvider? clock = null)
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;
    public async Task<CpuSpecificationDryRunReport> RunAsync(CpuEvidenceManifest manifest, CancellationToken ct = default)
    {
        ValidateManifest(manifest);
        var before = await AuditAsync(ct);
        var cpus = await db.Hardware.AsNoTracking().Where(h => h.Kind == HardwareKind.Cpu)
            .Include(h => h.Brand).Include(h => h.Cpu).OrderBy(h => h.Id).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().Where(p => p.ExternalReference.Hardware.Kind == HardwareKind.Cpu)
            .Select(p => new { p.ExternalReference.HardwareId, p.Value }).ToListAsync(ct);
        var partIndex = parts.ToLookup(p => p.HardwareId, p => p.Value);
        var products = manifest.Products.ToLookup(p => p.HardwareId);
        var completed = manifest.CompletedSearches.ToDictionary(s => s.HardwareId);
        var duplicateModels = cpus.GroupBy(h => (CpuSpecificationMatcher.BrandKey(h.Brand.Name), CpuSpecificationMatcher.ModelKey(h.Model)))
            .Where(g => g.Count() > 1).SelectMany(g => g.Select(h => h.Id)).ToHashSet();
        var now = time.GetUtcNow();
        var rows = new List<CpuAnalysisRow>();
        foreach (var h in cpus)
        {
            ct.ThrowIfCancellationRequested();
            var identity = new CpuIdentity(h.Id, h.Brand.Name, h.Model, partIndex[h.Id].ToArray());
            var candidates = products[h.Id].ToArray();
            if (candidates.Length == 0)
            {
                rows.Add(new(identity, completed.TryGetValue(h.Id, out var search) ? CpuMatchStatus.NotFound : null,
                    search?.Note ?? "Not assessed: no completed manufacturer search; absence of evidence is not NotFound.", null, [], []));
                continue;
            }
            if (candidates.Length != 1 || duplicateModels.Contains(h.Id))
            {
                rows.Add(new(identity, CpuMatchStatus.ReviewRequired, "Multiple source candidates or duplicate catalog brand/model; no automatic merge.", null, [], []));
                continue;
            }
            var evidence = candidates[0];
            var match = CpuSpecificationMatcher.Match(identity, evidence, now);
            var invalid = evidence.Fields.Select(f => (Field: f, Error: CpuSpecificationMatcher.ValidateField(evidence, f, now)))
                .Where(f => f.Error != null).Select(f => $"{f.Field.Field}: {f.Error}").ToArray();
            var duplicates = evidence.Fields.GroupBy(f => f.Field).Where(g => g.Count() > 1).Select(g => $"{g.Key}: conflicting/duplicate observations.").ToArray();
            var errors = invalid.Concat(duplicates).ToArray();
            var differences = match.Status == CpuMatchStatus.ExactMatch && errors.Length == 0
                ? evidence.Fields.Select(f => CpuSpecificationMatcher.Difference(h.Cpu, f)).ToArray() : [];
            rows.Add(new(identity, errors.Length > 0 ? CpuMatchStatus.ReviewRequired : match.Status,
                errors.Length > 0 ? "Invalid field evidence; no proposed updates." : match.Reason,
                evidence.SourceUrl, differences, errors, evidence));
        }
        var after = await AuditAsync(ct);
        var missing = new Dictionary<string, int>
        {
            ["Cores"] = cpus.Count(h => h.Cpu?.Cores == null), ["Threads"] = cpus.Count(h => h.Cpu?.Threads == null),
            ["BaseClockGhz"] = cpus.Count(h => h.Cpu?.BaseClockGhz == null), ["BoostClockGhz"] = cpus.Count(h => h.Cpu?.BoostClockGhz == null),
            ["Socket"] = cpus.Count(h => string.IsNullOrWhiteSpace(h.Cpu?.Socket)), ["PowerWatts"] = cpus.Count(h => h.Cpu?.PowerWatts == null)
        };
        var ids = cpus.Select(h => h.Id).ToHashSet();
        return new(now, before, after, before == after, cpus.Count,
            cpus.GroupBy(h => h.Brand.Name).ToDictionary(g => g.Key, g => g.Count()),
            rows.Count(r => products[r.Hardware.HardwareId].Any(p => CpuSpecificationMatcher.ValidProductSource(p, now))),
            rows.Count(r => r.Status == CpuMatchStatus.ExactMatch), rows.Count(r => r.Status == CpuMatchStatus.ReviewRequired),
            rows.Count(r => r.Status == CpuMatchStatus.NotFound), rows.Count(r => r.Status == null), missing,
            ["TDP / Processor Base Power / Maximum Turbo Power semantics", "L2 cache", "L3 cache", "Family", "Generation", "Architecture",
             "Manufacturing technology (vendor label)", "DDR4 / DDR5 memory types", "PCIe versions", "Release date with precision", "Hybrid P/E base frequencies", "Per-field source/verification/history"],
            rows, manifest.Products.Select(p => p.HardwareId).Concat(manifest.CompletedSearches.Select(s => s.HardwareId)).Where(id => !ids.Contains(id)).Distinct().ToArray());
    }

    private async Task<CpuDatabaseAudit> AuditAsync(CancellationToken ct)
    {
        var hardware = await db.Hardware.AsNoTracking().OrderBy(h => h.Id)
            .Select(h => new { h.Id, h.Model, h.Slug, h.Kind, h.BrandId, h.ManufacturerId, h.IsPublished, h.UpdatedAt, h.Cpu }).ToListAsync(ct);
        var benchmarks = await db.BenchmarkResults.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
        return new(hardware.Count, benchmarks.Count, hardware.Count(h => h.IsPublished), hardware.Count(h => h.Cpu != null),
            Hash(hardware), Hash(benchmarks));
    }
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));

    public static void ValidateManifest(CpuEvidenceManifest manifest)
    {
        if (manifest.Products == null || manifest.CompletedSearches == null || manifest.Products.Count > 10000 || manifest.CompletedSearches.Count > 10000)
            throw new InvalidDataException("Evidence manifest must contain bounded Products and CompletedSearches arrays.");
        foreach (var p in manifest.Products)
            if (p == null || p.HardwareId <= 0 || p.Fields == null || p.Fields.Count > 40 || p.PartNumbers == null || p.PartNumbers.Count > 100 ||
                p.Brand == null || p.CatalogModel == null || p.SourceUrl == null || p.ProductName == null || p.ProductId == null ||
                p.ReviewNote == null || p.TermsUrl == null || p.PartNumbers.Any(n => string.IsNullOrWhiteSpace(n)) ||
                p.Fields.Any(f => f == null || f.Value == null || f.SourceUrl == null || f.SourceLabel == null))
                throw new InvalidDataException("Invalid product/field evidence structure.");
        foreach (var p in manifest.Products)
            if (p.Brand.Length > 100 || p.CatalogModel.Length > 160 || p.ProductName.Length > 400 || p.ProductId.Length > 160 ||
                p.SourceUrl.Length > 1000 || p.TermsUrl.Length > 1000 || p.ReviewNote.Length > 2000 || p.PartNumbers.Any(n => n.Length > 160) ||
                p.Fields.Any(f => f.SourceUrl.Length > 1000 || f.SourceLabel.Length > 160 || f.Unit?.Length > 30))
                throw new InvalidDataException("Evidence metadata exceeds bounded lengths.");
        if (manifest.CompletedSearches.Any(s => s == null || s.HardwareId <= 0 || string.IsNullOrWhiteSpace(s.Note)) ||
            manifest.CompletedSearches.GroupBy(s => s.HardwareId).Any(g => g.Count() > 1))
            throw new InvalidDataException("Completed searches must have unique hardware IDs and explicit notes.");
    }
}
