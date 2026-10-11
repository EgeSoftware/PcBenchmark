using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;

namespace PcBenchmark.Infrastructure.Services;

public sealed record StoragePublicationRow(int HardwareId, HardwareKind Kind, string Brand, string Model,
    string Slug, bool PreviouslyPublished, string Status, IReadOnlyList<string> Issues);
public sealed record StoragePublicationAudit(int HardwareCount, int BenchmarkCount, IReadOnlyDictionary<HardwareKind, int> Counts,
    IReadOnlyDictionary<HardwareKind, int> Published, string HardwareInvariantSha256, string BenchmarkSha256, string ProvenanceSha256);
public sealed record StoragePublicationReport(bool DryRun, StoragePublicationAudit Before, StoragePublicationAudit After,
    IReadOnlyDictionary<string, string> SourceFileHashes, IReadOnlyList<StoragePublicationRow> Rows,
    int UpdatedHardware, bool InvariantsUnchanged, string Scope = "Development only; UserBenchmark remains blocked in Production");

// No importer, benchmark/specification writes, migrations or network collection. Only reviewed IsPublished changes.
public sealed class StorageCatalogPublication(PcBenchmarkDbContext db)
{
    public static readonly HardwareKind[] Kinds = [HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb];

    public async Task<StoragePublicationReport> RunAsync(string inputDirectory, bool publish, string environment, CancellationToken ct = default)
    {
        if (!environment.Equals("Development", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Storage publication analysis is restricted to Development.");
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Publication requires a dedicated clean context.");
        var streams = new List<FileStream>();
        try
        {
            var sourceRows = new List<UserBenchmarkRow>(); var hashes = new Dictionary<string, string>();
            foreach (var kind in Kinds)
            {
                var file = Path.Combine(Path.GetFullPath(inputDirectory), $"{kind.ToString().ToUpperInvariant()}_UserBenchmarks.csv");
                var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
                streams.Add(stream); // Keep every original CSV locked against modification until the transaction completes.
                hashes[Path.GetFileName(file)] = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct));
                var reader = await UserBenchmarkCsvReader.CreateAsync(stream, ct);
                await foreach (var parsed in reader.ReadAsync(stream, kind, ct))
                    if (parsed.Value is { } row) sourceRows.Add(row); // Invalid CSV rows cannot supply publication evidence.
            }
            var sourceIndex = sourceRows.ToLookup(r => r.IdentityKey);
            var partOwners = sourceRows.Where(r => r.PartNumber != null).GroupBy(r => (r.Kind, r.Brand, Part: HardwareNormalization.PartKey(r.PartNumber!)))
                .ToDictionary(g => g.Key, g => g.Select(r => r.IdentityKey).Distinct().Count());
            await using var transaction = publish ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            var before = await AuditAsync(ct);
            var hardware = await db.Hardware.AsNoTracking().Where(h => Kinds.Contains(h.Kind)).Include(h => h.Brand).OrderBy(h => h.Id).ToListAsync(ct);
            var refs = await db.HardwareExternalReferences.AsNoTracking().Where(r => Kinds.Contains(r.Hardware.Kind))
                .Include(r => r.Source).Include(r => r.PartNumbers).ToListAsync(ct);
            var results = await db.BenchmarkResults.AsNoTracking().Where(r => Kinds.Contains(r.Metric.HardwareKind))
                .Include(r => r.Metric).ToListAsync(ct);
            var refIndex = refs.ToLookup(r => r.HardwareId); var resultIndex = results.ToLookup(r => r.HardwareId);
            var repeatedSlugs = await db.Hardware.AsNoTracking().GroupBy(h => h.Slug).Where(g => g.Count() > 1).Select(g => g.Key).ToListAsync(ct);
            var reportRows = new List<StoragePublicationRow>();
            foreach (var h in hardware)
            {
                var issues = new List<string>(); var matches = refIndex[h.Id].ToArray();
                if (string.IsNullOrWhiteSpace(h.Brand.Name) || string.IsNullOrWhiteSpace(h.Model) ||
                    !Regex.IsMatch(h.Slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || h.Slug.Length > 180 || repeatedSlugs.Contains(h.Slug))
                    issues.Add("Missing or invalid brand/model/unique slug.");
                if (matches.Length != 1) issues.Add("Expected exactly one matching external reference.");
                else
                {
                    var reference = matches[0]; var candidates = sourceIndex[reference.IdentityKey].ToArray();
                    var original = candidates.FirstOrDefault();
                    if (reference.Source.Name != HardwareCsvImportService.SourceName || reference.Source.ReferenceUrl != HardwareCsvImportService.SourceUrl)
                        issues.Add("Unexpected source name or base URL.");
                    if (original == null || candidates.Select(r => r.Fingerprint).Distinct().Count() != 1)
                        issues.Add("Original CSV identity is missing or has conflicting observations.");
                    else
                    {
                        if (original.Kind != h.Kind || original.Brand != h.Brand.Name || original.Model != h.Model ||
                            reference.NormalizedBrand != original.Brand || reference.NormalizedModel != original.Model ||
                            reference.ProviderProductId != original.ProviderProductId || reference.SourceUrl != original.Url || reference.LastFingerprint != original.Fingerprint)
                            issues.Add("Brand/model/kind/source product/URL/fingerprint mismatch.");
                        var sourceParts = candidates.Where(r => r.PartNumber != null).Select(r => HardwareNormalization.PartKey(r.PartNumber!)).ToHashSet();
                        var dbParts = reference.PartNumbers.Select(p => p.NormalizedValue).ToHashSet();
                        if (!sourceParts.SetEquals(dbParts) || sourceParts.Any(part => partOwners[(h.Kind, original.Brand, part)] > 1))
                            issues.Add("Part numbers differ or belong to multiple source identities.");
                        var slug = HardwareNormalization.Slug(original);
                        var collisionSlug = $"{slug}-{original.IdentityKey}";
                        if (collisionSlug.Length > 180) collisionSlug = $"{slug[..115]}-{original.IdentityKey}";
                        if (h.Slug != slug && h.Slug != collisionSlug) issues.Add("Slug differs from deterministic import identity.");
                        var benchmark = resultIndex[h.Id].OrderByDescending(b => b.Id).FirstOrDefault();
                        if (benchmark == null || benchmark.ExternalReferenceId != reference.Id || benchmark.SourceId != reference.SourceId ||
                            benchmark.Metric.HardwareKind != h.Kind || benchmark.Value != original.Benchmark || benchmark.Rank != original.Rank ||
                            benchmark.SampleCount != original.Samples || benchmark.IsComparable || benchmark.MeasuredAt != null || benchmark.Metric.Unit != null)
                            issues.Add("Benchmark observation/source or unverified-comparison policy mismatch.");
                    }
                }
                reportRows.Add(new(h.Id, h.Kind, h.Brand.Name, h.Model, h.Slug, h.IsPublished,
                    issues.Count == 0 ? "ValidatedDevelopmentCatalog" : "ReviewRequired", issues));
            }
            var eligible = reportRows.Where(r => r.Status == "ValidatedDevelopmentCatalog" && !r.PreviouslyPublished).Select(r => r.HardwareId).ToArray();
            var updated = 0;
            if (publish)
            {
                foreach (var chunk in eligible.Chunk(500))
                    updated += await db.Hardware.Where(h => chunk.Contains(h.Id) && Kinds.Contains(h.Kind) && !h.IsPublished)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(h => h.IsPublished, true), ct);
                if (updated != eligible.Length) throw new InvalidOperationException("Publication row count changed during validation; rollback.");
            }
            var after = await AuditAsync(ct);
            var unchanged = before.HardwareInvariantSha256 == after.HardwareInvariantSha256 && before.BenchmarkSha256 == after.BenchmarkSha256 && before.ProvenanceSha256 == after.ProvenanceSha256;
            foreach (var kind in Enum.GetValues<HardwareKind>())
            {
                var expected = before.Published.GetValueOrDefault(kind) + (publish ? eligible.Count(id => hardware.Single(h => h.Id == id).Kind == kind) : 0);
                unchanged &= after.Published.GetValueOrDefault(kind) == expected;
            }
            if (!unchanged) throw new InvalidOperationException("Unexpected data change; publication transaction will roll back.");
            if (transaction != null) await transaction.CommitAsync(ct);
            return new(!publish, before, after, hashes, reportRows, updated, unchanged);
        }
        finally { foreach (var stream in streams) await stream.DisposeAsync(); }
    }

    private async Task<StoragePublicationAudit> AuditAsync(CancellationToken ct)
    {
        var hardware = await db.Hardware.AsNoTracking().OrderBy(h => h.Id).Select(h => new
        { h.Id, h.BrandId, h.Model, h.Slug, h.Kind, h.ManufacturerId, h.UpdatedAt, h.Cpu, h.Gpu, h.Ram, h.Ssd, h.Motherboard }).ToListAsync(ct);
        var published = await db.Hardware.AsNoTracking().Where(h => h.IsPublished).GroupBy(h => h.Kind).Select(g => new { Kind = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Kind, g => g.Count, ct);
        var benchmarks = await db.BenchmarkResults.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
        var references = await db.HardwareExternalReferences.AsNoTracking().OrderBy(r => r.Id).Select(r => new
        { r.Id, r.HardwareId, r.SourceId, r.IdentityKey, r.ProviderProductId, r.NormalizedBrand, r.NormalizedModel, r.SourceUrl, r.LastFingerprint, r.FirstSeenAt, r.LastSeenAt }).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().OrderBy(p => p.Id).Select(p => new { p.Id, p.ExternalReferenceId, p.Value, p.NormalizedValue }).ToListAsync(ct);
        return new(hardware.Count, benchmarks.Count, hardware.GroupBy(h => h.Kind).ToDictionary(g => g.Key, g => g.Count()), published,
            Hash(hardware), Hash(benchmarks), Hash(new { references, parts }));
    }
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
