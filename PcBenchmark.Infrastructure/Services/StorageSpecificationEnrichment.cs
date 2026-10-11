using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Services;

public sealed record StorageDatabaseAudit(int HardwareCount, int BenchmarkCount, int PublishedCount, int RamSpecificationCount,
    int SsdSpecificationCount, string HardwareHash, string BenchmarkHash, string ReferencesHash, string? EvidenceHash, string? StorageProjectionHash);
public sealed record StorageCategorySummary(string SourceKey, HardwareKind Kind, int HardwareCount, int SourceProducts,
    int ExactMatch, int ReviewRequired, int NotFound, int UniqueHardware, int PotentialFieldCount,
    IReadOnlyDictionary<StorageField, int> FieldCoverage, IReadOnlyList<StorageField> MissingFields);
public sealed record StorageDryRunReport(DateTimeOffset ObservedAt, IReadOnlyList<StorageDataset> Sources,
    StorageDatabaseAudit Before, StorageDatabaseAudit After, bool DatabaseUnchanged,
    IReadOnlyList<StorageCategorySummary> Categories, IReadOnlyList<StorageMatch> Rows,
    int UniqueExactHardware, int PotentialUniqueFields, int SafelyImportableHardware = 0, int SavedRows = 0);
public sealed record StorageImportResult(int InsertedObservations, int UnchangedObservations, int MaterializedHardware, IReadOnlyList<string> Errors);

public sealed class StorageSpecificationEnrichment(PcBenchmarkDbContext db)
{
    private static readonly HardwareKind[] Kinds = [HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb];
    public async Task<StorageDryRunReport> AnalyzeAsync(IReadOnlyList<StorageDataset> sources, CancellationToken ct = default)
    {
        if (sources.Select(s => s.SourceKey).Distinct().Count() != sources.Count) throw new InvalidDataException("Duplicate source keys.");
        var before = await AuditAsync(ct); var now = DateTimeOffset.UtcNow;
        var indexes = sources.ToDictionary(s => s.SourceKey, s => new StorageMatchIndex(s));
        var hardware = await db.Hardware.AsNoTracking().Where(h => Kinds.Contains(h.Kind)).Include(h => h.Brand).Include(h => h.Ram).Include(h => h.Ssd).OrderBy(h => h.Id).ToListAsync(ct);
        if (await EvidenceTablesExistAsync(ct))
        {
            var hdds = await db.HddSpecifications.AsNoTracking().ToDictionaryAsync(x => x.HardwareId, ct);
            var usbs = await db.UsbSpecifications.AsNoTracking().ToDictionaryAsync(x => x.HardwareId, ct);
            foreach (var h in hardware) { h.Hdd = hdds.GetValueOrDefault(h.Id); h.Usb = usbs.GetValueOrDefault(h.Id); }
        }
        var parts = await db.HardwarePartNumbers.AsNoTracking().Select(p => new { p.ExternalReference.HardwareId, p.Value }).ToListAsync(ct);
        var observations = await EvidenceTablesExistAsync(ct) ? await db.StorageFieldObservations.AsNoTracking()
            .Where(o => o.Verified && o.Source.ImportAllowed && o.Source.UpstreamRightsVerified && o.Source.CommercialReuseVerified)
            .ToListAsync(ct) : [];
        var rows = new List<StorageMatch>();
        foreach (var h in hardware)
        {
            ct.ThrowIfCancellationRequested();
            var known = CurrentFields(h);
            foreach (var g in observations.Where(o => o.HardwareId == h.Id).GroupBy(o => o.Field))
                if (g.Select(o => o.Value).Distinct().Count() == 1) known.TryAdd(g.Key, g.First().Value);
            var identity = new StorageIdentity(h.Id, h.Kind, h.Brand.Name, h.Model, parts.Where(p => p.HardwareId == h.Id).Select(p => p.Value).Distinct().ToArray(), known);
            foreach (var source in sources)
            {
                var row = StorageSpecificationMatcher.Match(identity, source, now, indexes[source.SourceKey]);
                if (observations.Where(o => o.HardwareId == h.Id).GroupBy(o => o.Field).Any(g => g.Select(o => (o.Value, o.Unit)).Distinct().Count() > 1))
                    row = row with { Status = StorageMatchStatus.ReviewRequired, PotentialFields = [], Errors = row.Errors.Append("Conflicting stored field provenance.").ToArray() };
                if (row.Status == StorageMatchStatus.ExactMatch)
                {
                    var duplicateSql = hardware.Count(other => other.Id != h.Id && other.Kind == h.Kind && StorageSpecificationMatcher.BrandKey(other.Brand.Name) == StorageSpecificationMatcher.BrandKey(h.Brand.Name) &&
                        (StorageSpecificationMatcher.ModelKey(other.Brand.Name, other.Model) == StorageSpecificationMatcher.ModelKey(h.Brand.Name, h.Model) ||
                        parts.Where(p => p.HardwareId == other.Id).Any(p => identity.PartNumbers.Select(StorageSpecificationMatcher.Key).Contains(StorageSpecificationMatcher.Key(p.Value))))) > 0;
                    if (duplicateSql) row = row with { Status = StorageMatchStatus.ReviewRequired, PotentialFields = [], Errors = ["Duplicate SQL model/part identity."] };
                }
                rows.Add(row);
            }
        }
        // Contradictory source claims never overwrite one another, even before permissions are reviewed.
        foreach (var group in rows.Where(r => r.Status == StorageMatchStatus.ExactMatch).GroupBy(r => r.Hardware.HardwareId))
        {
            var conflicts = group.SelectMany(r => r.PotentialFields).GroupBy(f => f.Field).Where(g => g.Select(f => (StorageSpecificationMatcher.Key(f.Value), f.Unit)).Distinct().Count() > 1).Select(g => g.Key).ToArray();
            if (conflicts.Length == 0) continue;
            foreach (var row in group.ToArray())
            { var index = rows.IndexOf(row); rows[index] = row with { Status = StorageMatchStatus.ReviewRequired, PotentialFields = [], Errors = row.Errors.Concat(conflicts.Select(f => "Cross-source conflict: " + f)).ToArray() }; }
        }
        var categories = new List<StorageCategorySummary>();
        foreach (var source in sources)
        foreach (var kind in Kinds)
        {
            var subset = rows.Where(r => r.SourceKey == source.SourceKey && r.Hardware.Kind == kind).ToArray();
            var exact = subset.Where(r => r.Status == StorageMatchStatus.ExactMatch).ToArray();
            var coverage = Enum.GetValues<StorageField>().Where(f => StorageSpecificationMatcher.AllowedField(kind, f)).ToDictionary(f => f, f => exact.Count(r => r.PotentialFields.Any(p => p.Field == f)));
            categories.Add(new(source.SourceKey, kind, subset.Length, source.Products.Count(p => p.Kind == kind), exact.Length,
                subset.Count(r => r.Status == StorageMatchStatus.ReviewRequired), subset.Count(r => r.Status == StorageMatchStatus.NotFound), exact.Select(r => r.Hardware.HardwareId).Distinct().Count(),
                exact.Sum(r => r.PotentialFields.Count), coverage, coverage.Where(p => p.Value == 0).Select(p => p.Key).ToArray()));
        }
        var after = await AuditAsync(ct); var exactRows = rows.Where(r => r.Status == StorageMatchStatus.ExactMatch).ToArray();
        return new(now, sources, before, after, before == after, categories, rows, exactRows.Select(r => r.Hardware.HardwareId).Distinct().Count(),
            exactRows.SelectMany(r => r.PotentialFields.Select(f => (r.Hardware.HardwareId, f.Field))).Distinct().Count());
    }
    // Not exposed by the stage-6 CLI. The caller must obtain a separate import approval.
    // Entire run is one transaction; batch saves do not leave partial commits.
    public async Task<StorageImportResult> ImportApprovedAsync(IReadOnlyList<StorageDataset> sources, bool separatelyApproved,
        int batchSize = 200, CancellationToken ct = default)
    {
        if (!separatelyApproved) throw new InvalidOperationException("Separate real-import approval required.");
        if (batchSize is < 1 or > 1000 || db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Invalid batch size or dirty context.");
        if (sources.Any(s => !s.ImportAllowed)) throw new InvalidOperationException("ImportAllowed=false source is blocked.");
        if (!await EvidenceTablesExistAsync(ct)) throw new InvalidOperationException("Reviewed migration has not been applied; this service never applies it.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var licenses = await db.SpecificationDataSources.AsNoTracking().ToListAsync(ct);
        foreach (var s in sources)
        {
            var permission = licenses.SingleOrDefault(p => p.Key == s.SourceKey && p.DatasetSha256 == s.DatasetSha256);
            if (permission is not { ImportAllowed: true, CommercialReuseVerified: true, UpstreamRightsVerified: true, RightsReviewedAt: not null } ||
                string.IsNullOrWhiteSpace(permission.PermissionReference) || permission.Revision != s.Revision || permission.License != s.License || permission.LicenseUrl != s.LicenseUrl ||
                permission.SourceUrl != s.RepositoryUrl || permission.Attribution != s.Attribution || permission.Changes != s.Changes)
                throw new InvalidOperationException("Persisted rights approval for this exact snapshot is missing/mismatched.");
        }
        var report = await AnalyzeAsync(sources, ct);
        if (!report.DatabaseUnchanged) throw new InvalidOperationException("Concurrent database modification detected.");
        var inserted = 0; var unchanged = 0; var touched = new HashSet<int>();
        var errors = report.Rows.Where(r => r.Status == StorageMatchStatus.ReviewRequired).Select(r => $"{r.Hardware.HardwareId}/{r.SourceKey}: {string.Join("; ", r.Errors)}").ToList();
        var planned = new List<(StorageMatch Row, StorageDataset Dataset, StorageProduct Product, StorageClaim Claim, int SourceId)>();
        foreach (var row in report.Rows.Where(r => r.Status == StorageMatchStatus.ExactMatch))
        {
            var dataset = sources.Single(s => s.SourceKey == row.SourceKey); var product = dataset.Products.Single(p => p.Id == row.CandidateIds.Single());
            foreach (var f in product.Fields)
            {
                if (!f.Verified || string.IsNullOrWhiteSpace(f.VerificationReference) || StorageSpecificationMatcher.Validate(f, row.Hardware.Kind, DateTimeOffset.UtcNow) != null || f.Field == StorageField.ReportedSpeedMhz)
                { errors.Add($"{row.Hardware.HardwareId}/{f.Field}: unverified or ambiguous field; blocked."); continue; }
                planned.Add((row, dataset, product, f, licenses.Single(l => l.Key == dataset.SourceKey && l.DatasetSha256 == dataset.DatasetSha256).Id));
            }
        }
        // Every exact identity is re-evaluated above inside the serializable transaction.
        foreach (var batch in planned.Chunk(batchSize))
        {
            foreach (var item in batch)
            {
                ct.ThrowIfCancellationRequested();
                var (row, dataset, product, claim, sourceId) = item;
                var old = await db.StorageFieldObservations.SingleOrDefaultAsync(o => o.HardwareId == row.Hardware.HardwareId && o.SourceId == sourceId && o.ProductId == product.Id && o.Field == claim.Field, ct);
                if (old != null)
                {
                    if (old.Value != claim.Value || old.Unit != claim.Unit || !old.Verified || old.SourceUrl != claim.SourceUrl || old.VerificationReference != claim.VerificationReference)
                        throw new InvalidOperationException("Stored provenance/value conflict; manual review required.");
                    unchanged++; continue;
                }
                db.StorageFieldObservations.Add(new() { HardwareId = row.Hardware.HardwareId, SourceId = sourceId, ProductId = product.Id,
                    Field = claim.Field, Value = claim.Value, Unit = claim.Unit, SourceUrl = claim.SourceUrl, ObservedAt = claim.ObservedAt, Verified = true,
                    VerificationReference = claim.VerificationReference!, IdentityEvidence = JsonSerializer.Serialize(new { row.Hardware.Brand, row.Hardware.Model, SqlPartNumbers = row.Hardware.PartNumbers, SourcePartNumbers = product.PartNumbers }) });
                await MaterializeAsync(row.Hardware, claim, ct); touched.Add(row.Hardware.HardwareId); inserted++;
            }
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(inserted, unchanged, touched.Count, errors);
    }
    private async Task MaterializeAsync(StorageIdentity identity, StorageClaim claim, CancellationToken ct)
    {
        // Only fields representable without conflating SATA bus and NVMe protocol are copied.
        var value = decimal.TryParse(claim.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
            && n == decimal.Truncate(n) && n <= int.MaxValue ? (int?)n : null;
        if (identity.Kind == HardwareKind.Ram && claim.Field is StorageField.CapacityGb or StorageField.MemoryType or StorageField.SpeedMtPerSecond or StorageField.ModuleCount)
        {
            var spec = await db.Set<RamSpecification>().FindAsync([identity.HardwareId], ct);
            if (spec == null) { spec = new() { HardwareId = identity.HardwareId }; db.Add(spec); }
            switch (claim.Field)
            { case StorageField.CapacityGb: spec.CapacityGb ??= value; break; case StorageField.MemoryType: spec.MemoryType ??= claim.Value; break;
                case StorageField.SpeedMtPerSecond: spec.SpeedMtPerSecond ??= value; break; case StorageField.ModuleCount: spec.ModuleCount ??= value; break; }
        }
        if (identity.Kind == HardwareKind.Ssd && claim.Field is StorageField.CapacityGb or StorageField.FormFactor or StorageField.ReadMegabytesPerSecond or StorageField.WriteMegabytesPerSecond)
        {
            var spec = await db.Set<SsdSpecification>().FindAsync([identity.HardwareId], ct);
            if (spec == null) { spec = new() { HardwareId = identity.HardwareId }; db.Add(spec); }
            switch (claim.Field)
            { case StorageField.CapacityGb: spec.CapacityGb ??= value; break; case StorageField.FormFactor: spec.FormFactor ??= claim.Value; break;
                case StorageField.ReadMegabytesPerSecond: spec.ReadMegabytesPerSecond ??= value; break; case StorageField.WriteMegabytesPerSecond: spec.WriteMegabytesPerSecond ??= value; break; }
        }
        if (identity.Kind == HardwareKind.Hdd)
        {
            var spec = await db.HddSpecifications.FindAsync([identity.HardwareId], ct);
            if (spec == null) { spec = new() { HardwareId = identity.HardwareId }; db.Add(spec); }
            switch (claim.Field)
            {
                case StorageField.CapacityGb: spec.CapacityGb ??= value; break; case StorageField.Rpm: spec.Rpm ??= value; break;
                case StorageField.ConnectionBus: spec.ConnectionBus ??= claim.Value; break; case StorageField.CacheMb: spec.CacheMb ??= value; break;
                case StorageField.FormFactor: spec.FormFactor ??= claim.Value; break; case StorageField.RecordingTechnology: spec.RecordingTechnology ??= claim.Value; break;
                case StorageField.ReadMegabytesPerSecond: spec.ReadMegabytesPerSecond ??= value; break; case StorageField.WriteMegabytesPerSecond: spec.WriteMegabytesPerSecond ??= value; break;
            }
        }
        if (identity.Kind == HardwareKind.Usb)
        {
            var spec = await db.UsbSpecifications.FindAsync([identity.HardwareId], ct);
            if (spec == null) { spec = new() { HardwareId = identity.HardwareId }; db.Add(spec); }
            switch (claim.Field)
            {
                case StorageField.CapacityGb: spec.CapacityGb ??= value; break; case StorageField.UsbStandard: spec.UsbStandard ??= claim.Value; break;
                case StorageField.UsbStandardOriginal: spec.UsbStandardOriginal ??= claim.Value; break; case StorageField.Connector: spec.Connector ??= claim.Value; break;
                case StorageField.DeviceClass: spec.DeviceClass ??= claim.Value; break;
                case StorageField.ReadMegabytesPerSecond: spec.ReadMegabytesPerSecond ??= value; break; case StorageField.WriteMegabytesPerSecond: spec.WriteMegabytesPerSecond ??= value; break;
            }
        }
    }
    private static Dictionary<StorageField, string> CurrentFields(Hardware h)
    {
        var values = new Dictionary<StorageField, string>();
        void Put(StorageField f, object? v) { if (v != null) values[f] = Convert.ToString(v, CultureInfo.InvariantCulture)!; }
        if (h.Ram != null) { Put(StorageField.CapacityGb, h.Ram.CapacityGb); Put(StorageField.MemoryType, h.Ram.MemoryType); Put(StorageField.SpeedMtPerSecond, h.Ram.SpeedMtPerSecond); Put(StorageField.ModuleCount, h.Ram.ModuleCount); }
        if (h.Ssd != null) { Put(StorageField.CapacityGb, h.Ssd.CapacityGb); Put(StorageField.FormFactor, h.Ssd.FormFactor); Put(StorageField.ReadMegabytesPerSecond, h.Ssd.ReadMegabytesPerSecond); Put(StorageField.WriteMegabytesPerSecond, h.Ssd.WriteMegabytesPerSecond); }
        if (h.Ssd?.Interface is "SATA" or "SAS" or "PCIe") Put(StorageField.ConnectionBus, h.Ssd.Interface);
        if (h.Ssd?.Interface == "NVMe") Put(StorageField.Protocol, h.Ssd.Interface);
        if (h.Hdd != null) { Put(StorageField.CapacityGb, h.Hdd.CapacityGb); Put(StorageField.Rpm, h.Hdd.Rpm); Put(StorageField.ConnectionBus, h.Hdd.ConnectionBus); Put(StorageField.CacheMb, h.Hdd.CacheMb); Put(StorageField.FormFactor, h.Hdd.FormFactor); Put(StorageField.ReadMegabytesPerSecond, h.Hdd.ReadMegabytesPerSecond); Put(StorageField.WriteMegabytesPerSecond, h.Hdd.WriteMegabytesPerSecond); Put(StorageField.RecordingTechnology, h.Hdd.RecordingTechnology); }
        if (h.Usb != null) { Put(StorageField.CapacityGb, h.Usb.CapacityGb); Put(StorageField.UsbStandard, h.Usb.UsbStandard); Put(StorageField.UsbStandardOriginal, h.Usb.UsbStandardOriginal); Put(StorageField.Connector, h.Usb.Connector); Put(StorageField.DeviceClass, h.Usb.DeviceClass); Put(StorageField.ReadMegabytesPerSecond, h.Usb.ReadMegabytesPerSecond); Put(StorageField.WriteMegabytesPerSecond, h.Usb.WriteMegabytesPerSecond); }
        return values;
    }
    public Task<int> EvidenceTableCountAsync(CancellationToken ct = default) => db.Database.IsSqlServer() ?
        db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('SpecificationDataSources','StorageFieldObservations','HddSpecifications','UsbSpecifications')").SingleAsync(ct) :
        db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE type='table' AND name IN ('SpecificationDataSources','StorageFieldObservations','HddSpecifications','UsbSpecifications')").SingleAsync(ct);
    private async Task<bool> EvidenceTablesExistAsync(CancellationToken ct) => await EvidenceTableCountAsync(ct) == 4;
    private async Task<StorageDatabaseAudit> AuditAsync(CancellationToken ct)
    {
        var hardware = await db.Hardware.AsNoTracking().OrderBy(h => h.Id).Select(h => new { h.Id, h.BrandId, Brand = h.Brand.Name, h.ManufacturerId, h.Kind, h.Model, h.Slug, h.IsPublished, h.UpdatedAt, h.Cpu, h.Gpu, h.Ram, h.Ssd,
            Motherboard = h.Motherboard == null ? null : new { h.Motherboard.HardwareId, h.Motherboard.Socket, h.Motherboard.MemoryType, h.Motherboard.FormFactor } }).ToListAsync(ct);
        var benchmarks = await db.BenchmarkResults.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
        var references = await db.HardwareExternalReferences.AsNoTracking().OrderBy(r => r.Id).Select(r => new { r.Id, r.HardwareId, r.IdentityKey, r.SourceId, r.ProviderProductId, r.SourceUrl, r.NormalizedBrand, r.NormalizedModel, r.LastFingerprint }).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().OrderBy(p => p.Id).Select(p => new { p.Id, p.ExternalReferenceId, p.Value, p.NormalizedValue }).ToListAsync(ct);
        string? evidenceHash = null;
        string? storageProjectionHash = null;
        if (await EvidenceTablesExistAsync(ct))
        {
            var sources = await db.SpecificationDataSources.AsNoTracking().OrderBy(s => s.Id).ToListAsync(ct);
            var fields = await db.StorageFieldObservations.AsNoTracking().OrderBy(o => o.Id).Select(o => new { o.Id, o.HardwareId, o.SourceId, o.ProductId, o.Field, o.Value, o.Unit, o.SourceUrl, o.ObservedAt, o.Verified, o.VerificationReference, o.IdentityEvidence }).ToListAsync(ct);
            evidenceHash = Hash(new { sources, fields });
            var hdds = await db.HddSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            var usbs = await db.UsbSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            storageProjectionHash = Hash(new { hdds, usbs });
        }
        return new(hardware.Count, benchmarks.Count, hardware.Count(h => h.IsPublished), hardware.Count(h => h.Ram != null), hardware.Count(h => h.Ssd != null), Hash(hardware), Hash(benchmarks), Hash(new { references, parts }), evidenceHash, storageProjectionHash);
    }
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
