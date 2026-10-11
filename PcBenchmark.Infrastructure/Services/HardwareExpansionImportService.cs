using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;

namespace PcBenchmark.Infrastructure.Services;

public sealed record ExpansionDatabaseAudit(int HardwareCount, int BenchmarkCount, int PublishedCount,
    IReadOnlyDictionary<HardwareKind, int> Categories, string HardwareHash, string BenchmarkHash, string IdentityHash, string SpecificationsHash);
public sealed record ExpansionSourceReport(string SourceKey, string SourceUrl, string Revision, string Sha256, string License,
    string LicenseUrl, string Attribution, string RightsStatus, bool ImportAllowed,
    IReadOnlyDictionary<HardwareKind, int> ProductCounts, IReadOnlyDictionary<string, int> FieldCoverage,
    int ExactMatch, int ReviewRequired, int NotFound, IReadOnlyList<ExpansionMatch> Rows);
public sealed record ExpansionDryRunReport(ExpansionDatabaseAudit Before, ExpansionDatabaseAudit After, bool DatabaseUnchanged,
    IReadOnlyList<ExpansionSourceReport> Sources, int SavedRows = 0);
public sealed record ReviewedNewHardware(string ProductId, string Slug, string ReviewReference);
public sealed record ExpansionImportResult(int CreatedHardware, int InsertedEvidence, int UnchangedEvidence);

public sealed class HardwareExpansionImportService(PcBenchmarkDbContext db)
{
    public async Task<ExpansionDryRunReport> DryRunAsync(IReadOnlyList<ExpansionDataset> sources, CancellationToken ct = default)
    {
        if (sources.Select(s => s.SourceKey).Distinct().Count() != sources.Count) throw new InvalidDataException("Duplicate source keys.");
        var before = await AuditAsync(ct);
        var identities = await IdentitiesAsync(ct);
        var reports = new List<ExpansionSourceReport>();
        foreach (var s in sources)
        {
            HardwareExpansionDatasetReader.ValidateProducts(s.Products);
            var groups = s.Products.GroupBy(p => (p.Kind, HardwareExpansionRules.BrandKey(p.Brand))).ToDictionary(g => g.Key, g => (IReadOnlyList<ExpansionProduct>)g.ToArray());
            var rows = s.Products.Select(p => HardwareExpansionMatcher.Match(p, identities,
                groups[(p.Kind, HardwareExpansionRules.BrandKey(p.Brand))])).ToArray();
            reports.Add(new(s.SourceKey, s.SourceUrl, s.Revision, s.Sha256, s.License, s.LicenseUrl, s.Attribution,
                s.RightsStatus, s.ImportAllowed, HardwareExpansionRules.Kinds.ToDictionary(k => k, k => s.Products.Count(p => p.Kind == k)),
                s.Products.SelectMany(p => p.Fields.Select(f => p.Kind + "." + f.Field)).GroupBy(f => f).ToDictionary(g => g.Key, g => g.Count()),
                rows.Count(r => r.Status == ExpansionMatchStatus.ExactMatch), rows.Count(r => r.Status == ExpansionMatchStatus.ReviewRequired),
                rows.Count(r => r.Status == ExpansionMatchStatus.NotFound), rows));
        }
        var after = await AuditAsync(ct);
        return new(before, after, Hash(before) == Hash(after), reports);
    }
    // Deliberately absent from the CLI. Future onboarding needs a separate rights and identity review.
    public async Task<ExpansionImportResult> ImportApprovedAsync(ExpansionDataset dataset, bool separatelyApproved,
        IReadOnlyList<ReviewedNewHardware>? reviewedNew = null, CancellationToken ct = default)
    {
        if (!separatelyApproved || !dataset.ImportAllowed || db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Import approval/clean context required.");
        HardwareExpansionDatasetReader.ValidateProducts(dataset.Products);
        if (dataset.Sha256.Length != 64 || !dataset.Sha256.All(char.IsAsciiHexDigit) || string.IsNullOrWhiteSpace(dataset.Revision)
            || dataset.Revision.Length > 100 || !HardwareExpansionRules.Https(dataset.SourceUrl) || !HardwareExpansionRules.Https(dataset.LicenseUrl))
            throw new InvalidDataException("Valid pinned snapshot and source/license URLs required.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var permission = await db.SpecificationDataSources.SingleOrDefaultAsync(s => s.Key == dataset.SourceKey, ct);
        if (permission == null || !HardwareExpansionRules.RightsApproved(permission) || permission.Revision != dataset.Revision
            || permission.DatasetSha256 != dataset.Sha256 || permission.SourceUrl != dataset.SourceUrl || permission.License != dataset.License
            || permission.LicenseUrl != dataset.LicenseUrl || permission.Attribution != dataset.Attribution)
            throw new InvalidOperationException("Persisted rights approval for exact source/revision/hash is required.");
        var reviews = (reviewedNew ?? []).ToDictionary(r => r.ProductId);
        var identities = (await IdentitiesAsync(ct)).ToList();
        var created = 0; var inserted = 0; var unchanged = 0;
        foreach (var product in dataset.Products)
        {
            if (JsonSerializer.Serialize(new { product.Brand, product.Model, product.Variant, product.PartNumbers }).Length > 2000)
                throw new InvalidDataException("Identity evidence exceeds persistence limit.");
            if (product.Fields.Any(f => !f.Verified || string.IsNullOrWhiteSpace(f.VerificationReference)))
                throw new InvalidOperationException("Per-field verification required; downloaded observations cannot be imported directly.");
            var match = HardwareExpansionMatcher.Match(product, identities, dataset.Products);
            if (match.Status == ExpansionMatchStatus.ReviewRequired) throw new InvalidOperationException("Ambiguous/duplicate identity requires review.");
            var productRef = await db.HardwareSpecificationProductReferences.SingleOrDefaultAsync(r => r.SourceId == permission.Id && r.ProductId == product.Id, ct);
            Hardware hardware;
            if (match.Status == ExpansionMatchStatus.NotFound)
            {
                if (productRef != null || !reviews.TryGetValue(product.Id, out var review) || string.IsNullOrWhiteSpace(review.ReviewReference)
                    || !System.Text.RegularExpressions.Regex.IsMatch(review.Slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || review.Slug.Length > 180
                    || product.Model.Length > 160 || await db.Hardware.AnyAsync(h => h.Slug == review.Slug, ct))
                    throw new InvalidOperationException("New product needs a reviewed unique identity and slug.");
                var brandKey = HardwareExpansionRules.BrandKey(product.Brand);
                var brands = await db.Brands.ToListAsync(ct);
                var brandsMatched = brands.Where(b => HardwareExpansionRules.BrandKey(b.Name) == brandKey).ToArray();
                if (brandsMatched.Length > 1) throw new InvalidOperationException("Ambiguous SQL brand.");
                var brand = brandsMatched.SingleOrDefault() ?? new Brand { Name = product.Brand.Trim() };
                hardware = new() { Model = product.Model, Slug = review.Slug, Kind = product.Kind, Brand = brand, IsPublished = false, UpdatedAt = DateTimeOffset.UtcNow };
                db.Hardware.Add(hardware); await db.SaveChangesAsync(ct); created++;
                identities.Add(new(hardware.Id, hardware.Kind, product.Brand, product.Model, product.PartNumbers));
            }
            else hardware = await db.Hardware.SingleAsync(h => h.Id == match.HardwareId, ct);
            if (productRef != null && (productRef.HardwareId != hardware.Id || productRef.NormalizedBrand != HardwareExpansionRules.BrandKey(product.Brand)
                || productRef.NormalizedModel != HardwareExpansionRules.ModelKey(product.Brand, product.Model) || productRef.Variant != product.Variant
                || !productRef.PartNumbers.SequenceEqual(product.PartNumbers))) throw new InvalidOperationException("Stored source identity conflict.");
            if (productRef == null) db.HardwareSpecificationProductReferences.Add(new() { HardwareId = hardware.Id, SourceId = permission.Id,
                ProductId = product.Id, NormalizedBrand = HardwareExpansionRules.BrandKey(product.Brand), NormalizedModel = HardwareExpansionRules.ModelKey(product.Brand, product.Model),
                Variant = product.Variant, PartNumbers = product.PartNumbers });
            foreach (var field in product.Fields)
            {
                var json = field.Value.GetRawText();
                var old = await db.HardwareSpecificationEvidence.Where(e => e.HardwareId == hardware.Id && e.Field == field.Field).ToListAsync(ct);
                if (old.Any(e => e.ValueJson != json)) throw new InvalidOperationException("Conflicting field provenance; no overwrite allowed.");
                var existing = old.SingleOrDefault(e => e.SourceId == permission.Id && e.ProductId == product.Id);
                if (existing != null)
                {
                    if (!existing.Verified || existing.SourceUrl != field.SourceUrl || existing.VerificationReference != field.VerificationReference)
                        throw new InvalidOperationException("Stored field verification conflict.");
                    unchanged++; continue;
                }
                db.HardwareSpecificationEvidence.Add(new() { HardwareId = hardware.Id, SourceId = permission.Id, ProductId = product.Id,
                    Field = field.Field, ValueJson = json, SourceUrl = field.SourceUrl, ObservedAt = field.ObservedAt, Verified = true,
                    VerificationReference = field.VerificationReference!, IdentityEvidence = JsonSerializer.Serialize(new { product.Brand, product.Model, product.Variant, product.PartNumbers }) });
                await MaterializeAsync(hardware.Id, product.Kind, field, ct); inserted++;
            }
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(created, inserted, unchanged);
    }
    private async Task MaterializeAsync(int hardwareId, HardwareKind kind, ExpansionClaim claim, CancellationToken ct)
    {
        var type = HardwareExpansionRules.SpecificationType(kind)!;
        var property = type.GetProperty(claim.Field);
        if (property == null) return; // compatibility-only evidence does not invent a display specification
        var spec = await db.FindAsync(type, [hardwareId], ct);
        if (spec == null) { spec = Activator.CreateInstance(type)!; type.GetProperty("HardwareId")!.SetValue(spec, hardwareId); db.Add(spec); }
        var value = JsonSerializer.Deserialize(claim.Value.GetRawText(), property.PropertyType);
        var current = property.GetValue(spec);
        if (current != null && JsonSerializer.Serialize(current) != JsonSerializer.Serialize(value)) throw new InvalidOperationException("Existing specification conflict.");
        if (current == null) property.SetValue(spec, value);
    }
    private async Task<IReadOnlyList<ExpansionIdentity>> IdentitiesAsync(CancellationToken ct)
    {
        var rows = await db.Hardware.AsNoTracking().Where(h => HardwareExpansionRules.Kinds.Contains(h.Kind))
            .Select(h => new { h.Id, h.Kind, Brand = h.Brand.Name, h.Model }).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().Select(p => new { p.ExternalReference.HardwareId, p.Value }).ToListAsync(ct);
        var extra = await ExpansionSchemaExistsAsync(ct) ? await db.HardwareSpecificationProductReferences.AsNoTracking().ToListAsync(ct) : [];
        return rows.Select(h => new ExpansionIdentity(h.Id, h.Kind, h.Brand, h.Model,
            parts.Where(p => p.HardwareId == h.Id).Select(p => p.Value).Concat(extra.Where(p => p.HardwareId == h.Id).SelectMany(p => p.PartNumbers)).Distinct().ToArray())).ToArray();
    }
    public async Task<ExpansionDatabaseAudit> AuditAsync(CancellationToken ct = default)
    {
        var hardware = await db.Hardware.AsNoTracking().OrderBy(h => h.Id).Select(h => new { h.Id, h.Kind, h.BrandId, h.ManufacturerId, h.Model, h.Slug, h.IsPublished, h.UpdatedAt }).ToListAsync(ct);
        var benchmark = await db.BenchmarkResults.AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);
        var brands = await db.Brands.AsNoTracking().OrderBy(b => b.Id).ToListAsync(ct);
        var refs = await db.HardwareExternalReferences.AsNoTracking().OrderBy(r => r.Id).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
        var cpu = await db.Set<CpuSpecification>().AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
        var gpu = await db.Set<GpuSpecification>().AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
        var ram = await db.Set<RamSpecification>().AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
        var ssd = await db.Set<SsdSpecification>().AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
        // Select only pre-stage-8 motherboard columns: this dry run must work before migration.
        var board = await db.MotherboardSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).Select(x => new { x.HardwareId, x.Socket, x.MemoryType, x.FormFactor }).ToListAsync(ct);
        string? expansionHash = null;
        if (await ExpansionSchemaExistsAsync(ct))
        {
            var evidence = await db.HardwareSpecificationEvidence.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
            var identities = await db.HardwareSpecificationProductReferences.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
            var sources = await db.SpecificationDataSources.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
            var motherboards = await db.MotherboardSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            var psus = await db.PowerSupplySpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            var cases = await db.CaseSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            var coolers = await db.CpuCoolerSpecifications.AsNoTracking().OrderBy(x => x.HardwareId).ToListAsync(ct);
            expansionHash = Hash(new { evidence, identities, sources, motherboards, psus, cases, coolers });
        }
        return new(hardware.Count, benchmark.Count, hardware.Count(h => h.IsPublished), hardware.GroupBy(h => h.Kind).ToDictionary(g => g.Key, g => g.Count()),
            Hash(hardware), Hash(benchmark), Hash(new { brands, refs, parts }), Hash(new { cpu, gpu, ram, ssd, board, expansionHash }));
    }
    private Task<bool> ExpansionSchemaExistsAsync(CancellationToken ct) => SchemaExistsCoreAsync(ct);
    private async Task<bool> SchemaExistsCoreAsync(CancellationToken ct)
    {
        var sql = db.Database.IsSqlServer() ? "SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('HardwareSpecificationEvidence','HardwareSpecificationProductReferences','PowerSupplySpecifications','CaseSpecifications','CpuCoolerSpecifications')"
            : "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type='table' AND name IN ('HardwareSpecificationEvidence','HardwareSpecificationProductReferences','PowerSupplySpecifications','CaseSpecifications','CpuCoolerSpecifications')";
        return await db.Database.SqlQueryRaw<int>(sql).SingleAsync(ct) == 5;
    }
    private static string Hash<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
}
