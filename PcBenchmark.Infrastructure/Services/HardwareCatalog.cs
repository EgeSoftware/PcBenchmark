using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Services;

public sealed class EmptyHardwareCatalog : IHardwareCatalog
{
    public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(new CatalogPage(CatalogAvailability.NotConfigured, [])); }
    public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, IReadOnlyCollection<string>? brands, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(new CatalogPage(CatalogAvailability.NotConfigured, [])); }
    public Task<CatalogPage> SearchPageAsync(HardwareKind kind, CatalogQuery query, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); var q = query.Normalize(); return Task.FromResult(new CatalogPage(CatalogAvailability.NotConfigured, [], 0, q.Page, q.PageSize)); }
    public Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<Hardware?>(null); }
    public Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<ComparisonLink>>([]); }
    public Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Hardware>>([]); }
}

public sealed class HardwareCatalog(PcBenchmarkDbContext db, IMemoryCache cache, ILogger<HardwareCatalog> logger,
    CatalogVisibilityPolicy? policy = null, StorageEvidenceVisibility? storageEvidence = null,
    HardwareExpansionOptions? expansion = null) : IHardwareCatalog
{
    private readonly CatalogVisibilityPolicy visibility = policy ?? new();
    public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, CancellationToken cancellationToken) =>
        SearchPageAsync(kind, new(query, PageSize: 100), cancellationToken);

    public async Task<CatalogPage> SearchPageAsync(HardwareKind kind, CatalogQuery query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var request = query.Normalize();
        var term = request.Search;
        // Cache bounded category lists only; user-generated search terms do not grow the cache.
        var key = $"catalog:{kind}:{visibility.CacheScope}";
        // Revocable first-party permissions must be rechecked for each new-category request.
        var cacheable = !HardwareExpansionRules.Kinds.Contains(kind) && term == null
            && request is { Page: 1, PageSize: 100, BrandId: null, Sort: "az" };
        if (cacheable && cache.TryGetValue<CatalogPage>(key, out var cached) && cached is not null) return cached;
        try
        {
            var category = VisibleHardware().Where(h => h.Kind == kind);
            var brands = await category.GroupBy(h => new { h.BrandId, h.Brand.Name }).OrderBy(g => g.Key.Name)
                .Select(g => new CatalogBrand(g.Key.BrandId, g.Key.Name, g.Count())).ToListAsync(cancellationToken);
            var rows = category;
            if (request.BrandId is { } brandId) rows = rows.Where(h => h.BrandId == brandId);
            if (term != null)
            {
                var partTerm = PcBenchmark.Infrastructure.Import.HardwareNormalization.PartKey(term);
                if (db.Database.IsSqlServer())
                    rows = rows.Where(h => EF.Functions.Collate(h.Model, "Latin1_General_100_CI_AS").Contains(term)
                        || EF.Functions.Collate(h.Brand.Name, "Latin1_General_100_CI_AS").Contains(term)
                        || (partTerm.Length > 0 && db.HardwarePartNumbers.Any(p => p.ExternalReference.HardwareId == h.Id && p.NormalizedValue.Contains(partTerm))));
                else
                {
                    var lower = term.ToLowerInvariant();
                    rows = rows.Where(h => h.Model.ToLower().Contains(lower) || h.Brand.Name.ToLower().Contains(lower)
                        || (partTerm.Length > 0 && db.HardwarePartNumbers.Any(p => p.ExternalReference.HardwareId == h.Id && p.NormalizedValue.Contains(partTerm))));
                }
            }
            var total = await rows.CountAsync(cancellationToken);
            var pageNumber = Math.Min(request.Page, Math.Max(1, (int)Math.Ceiling((double)total / request.PageSize)));
            var ordered = OrderRows(rows, kind, request.Sort);
            var items = await ordered.Skip((pageNumber - 1) * request.PageSize).Take(request.PageSize)
                .Select(h => new HardwareOption(h.Id, h.Slug, HardwareContent.DisplayName(h.Brand.Name, h.Model), h.Kind, null))
                .ToListAsync(cancellationToken);
            if (items.Count > 0)
            {
                var ids = items.Select(h => h.Id).ToArray();
                var measurements = db.BenchmarkResults.AsNoTracking().Where(r => ids.Contains(r.HardwareId)
                    && r.SourceId > 0 && r.Metric.HardwareKind == kind
                    && (r.ExternalReferenceId == null || (r.ExternalReference!.HardwareId == r.HardwareId && r.ExternalReference.SourceId == r.SourceId)));
                var summaries = await measurements.Where(r => !measurements.Any(newer => newer.HardwareId == r.HardwareId && newer.Id > r.Id))
                    .Select(r => new { r.HardwareId, Benchmark = new CatalogBenchmark(r.Value, r.Rank, r.SampleCount,
                        r.Source.Name, r.ExternalReference != null ? r.ExternalReference.SourceUrl : r.Source.ReferenceUrl, r.Metric.Unit) })
                    .ToDictionaryAsync(r => r.HardwareId, r => r.Benchmark, cancellationToken);
                items = items.Select(h => h with { Benchmark = summaries.GetValueOrDefault(h.Id) }).ToList();
            }
            var page = new CatalogPage(CatalogAvailability.Available, items, total, pageNumber, request.PageSize, brands);
            if (cacheable) cache.Set(key, page, TimeSpan.FromMinutes(2));
            return page;
        }
        catch (SqlException ex) { logger.LogError(ex, "Hardware catalog query failed for {Kind}", kind); return new(CatalogAvailability.Unavailable, []); }
    }
    public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, IReadOnlyCollection<string>? brands, CancellationToken cancellationToken) =>
        SearchPageAsync(kind, new CatalogQuery(query, PageSize: 100), cancellationToken);
    public async Task<IReadOnlyList<Hardware>> ResolveBuilderAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        if (ids.Count > 26 || ids.Any(id => id <= 0)) throw new ArgumentException("Invalid build IDs.", nameof(ids));
        if (ids.Count == 0) return [];
        // One bounded identity query, using the same environment/source policy as catalog pages.
        return await VisibleHardware().Where(h => ids.Contains(h.Id)).Include(h => h.Brand).ToListAsync(cancellationToken);
    }
    public async Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken)
    {
        var hardware = await FullQuery().SingleOrDefaultAsync(h => h.IsPublished && h.Kind == kind && h.Slug == slug, cancellationToken);
        if (hardware != null && expansion?.ReadApprovedSchema == true)
        {
            if (kind == HardwareKind.Motherboard) hardware.Motherboard = await db.MotherboardSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
            if (kind == HardwareKind.PowerSupply) hardware.PowerSupply = await db.PowerSupplySpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
            if (kind == HardwareKind.Case) hardware.Case = await db.CaseSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
            if (kind == HardwareKind.CpuCooler) hardware.CpuCooler = await db.CpuCoolerSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
        }
        if (hardware != null && storageEvidence?.Enabled == true && kind is HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd or HardwareKind.Usb)
        {
            hardware.StorageFields = await db.StorageFieldObservations.AsNoTracking().Include(o => o.Source)
                .Where(o => o.HardwareId == hardware.Id && o.Verified && o.Source.ImportAllowed && o.Source.CommercialReuseVerified && o.Source.UpstreamRightsVerified)
                .ToListAsync(cancellationToken);
            // Projections are loaded only after schema approval; display still requires per-field permission/evidence.
            if (kind == HardwareKind.Hdd) hardware.Hdd = await db.HddSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
            if (kind == HardwareKind.Usb) hardware.Usb = await db.UsbSpecifications.AsNoTracking().SingleOrDefaultAsync(x => x.HardwareId == hardware.Id, cancellationToken);
        }
        return hardware;
    }
    public async Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken)
    {
        try
        {
            var visibleIds = VisibleHardware().Select(h => h.Id);
            return await db.PopularComparisons.AsNoTracking()
                .Where(p => p.IsPublished && p.Left.IsPublished && p.Right.IsPublished && p.Left.Kind == p.Right.Kind
                    && visibleIds.Contains(p.LeftHardwareId) && visibleIds.Contains(p.RightHardwareId)
                    && (p.Left.Kind == HardwareKind.Cpu || p.Left.Kind == HardwareKind.Gpu || p.Left.Kind == HardwareKind.Ram
                        || p.Left.Kind == HardwareKind.Ssd || p.Left.Kind == HardwareKind.Hdd || p.Left.Kind == HardwareKind.Usb)
                    && p.Left.Benchmarks.Any() && p.Right.Benchmarks.Any())
                .OrderBy(p => p.SortOrder).Take(6)
                .Select(p => new ComparisonLink(new(p.Left.Id, p.Left.Slug, p.Left.Brand.Name + " " + p.Left.Model, p.Left.Kind),
                    new(p.Right.Id, p.Right.Slug, p.Right.Brand.Name + " " + p.Right.Model, p.Right.Kind))).ToListAsync(cancellationToken);
        }
        catch (SqlException ex) { logger.LogError(ex, "Popular comparison query failed"); return []; }
    }
    public async Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken) =>
        await PublicHardware().Where(h => (h.Kind == HardwareKind.Cpu || h.Kind == HardwareKind.Gpu || h.Kind == HardwareKind.Ram
            || h.Kind == HardwareKind.Ssd || h.Kind == HardwareKind.Hdd || h.Kind == HardwareKind.Usb)
            && (h.Benchmarks.Any() || (h.Cpu != null && (h.Cpu.Cores != null || h.Cpu.Threads != null || h.Cpu.BaseClockGhz != null
                || h.Cpu.BoostClockGhz != null || h.Cpu.PowerWatts != null || !string.IsNullOrWhiteSpace(h.Cpu.Socket)))
                || (h.Gpu != null && (h.Gpu.VramGb != null || h.Gpu.MemoryBusBits != null || h.Gpu.PowerWatts != null
                    || !string.IsNullOrWhiteSpace(h.Gpu.MemoryType)))
                || (h.Ram != null && (h.Ram.CapacityGb != null || h.Ram.SpeedMtPerSecond != null || h.Ram.ModuleCount != null
                    || !string.IsNullOrWhiteSpace(h.Ram.MemoryType)))
                || (h.Ssd != null && (h.Ssd.CapacityGb != null || h.Ssd.ReadMegabytesPerSecond != null || h.Ssd.WriteMegabytesPerSecond != null
                    || !string.IsNullOrWhiteSpace(h.Ssd.Interface) || !string.IsNullOrWhiteSpace(h.Ssd.FormFactor)))))
            .OrderBy(h => h.Id).Take(24998)
            .Select(h => new Hardware { Id = h.Id, Slug = h.Slug, Model = h.Model, Kind = h.Kind, UpdatedAt = h.UpdatedAt })
            .ToListAsync(cancellationToken);
    private IQueryable<Hardware> PublicHardware()
    {
        var rows = db.Hardware.AsNoTracking().Where(h => h.IsPublished
            && !db.HardwareExternalReferences.Any(r => r.HardwareId == h.Id && r.Source.Name == HardwareContent.DevelopmentOnlySource)
            && !h.Benchmarks.Any(r => r.Source.Name == HardwareContent.DevelopmentOnlySource));
        if (expansion?.ReadApprovedSchema == true)
        {
            var now = DateTimeOffset.UtcNow;
            rows = rows.Where(h => !db.HardwareSpecificationProductReferences.Any(r => r.HardwareId == h.Id
                && (!r.Source.ImportAllowed || !r.Source.CommercialReuseVerified || !r.Source.UpstreamRightsVerified
                    || r.Source.PermissionReference == null || r.Source.PermissionReference == ""
                    || r.Source.RightsReviewedAt == null || r.Source.Name == HardwareContent.DevelopmentOnlySource)));
            if (db.Database.IsSqlServer())
                rows = rows.Where(h => !db.HardwareSpecificationProductReferences.Any(r => r.HardwareId == h.Id
                    && (r.Source.RightsReviewedAt <= DateTimeOffset.UnixEpoch || r.Source.RightsReviewedAt > now)));
            else
            {
                // SQLite cannot compare DateTimeOffset in SQL; test/local providers resolve only the small source registry.
                var invalidSources = db.SpecificationDataSources.AsNoTracking().AsEnumerable()
                    .Where(s => !HardwareExpansionRules.RightsApproved(s)).Select(s => s.Id).ToArray();
                rows = rows.Where(h => !db.HardwareSpecificationProductReferences.Any(r => r.HardwareId == h.Id && invalidSources.Contains(r.SourceId)));
            }
        }
        return rows;
    }
    private IQueryable<Hardware> VisibleHardware() => visibility.AllowDevelopmentSource
        ? db.Hardware.AsNoTracking().Where(h => h.IsPublished) : PublicHardware();
    private IQueryable<Hardware> OrderRows(IQueryable<Hardware> rows, HardwareKind kind, string sort)
    {
        if (sort == "az") return rows.OrderBy(h => h.Model).ThenBy(h => h.Id);
        if (sort == "za") return rows.OrderByDescending(h => h.Model).ThenByDescending(h => h.Id);
        // The same eligible, latest observation supplies both ordering and card data.
        var results = db.BenchmarkResults.AsNoTracking().Where(r => r.SourceId > 0 && r.Metric.HardwareKind == kind
            && (r.ExternalReferenceId == null || (r.ExternalReference!.HardwareId == r.HardwareId && r.ExternalReference.SourceId == r.SourceId)));
        var latestIds = results.GroupBy(r => r.HardwareId).Select(g => new { Id = g.Max(r => r.Id) });
        var latest = from result in db.BenchmarkResults.AsNoTracking()
                     join id in latestIds on result.Id equals id.Id select result;
        // Group once and left join, instead of repeating a correlated TOP(1) for each sort field and product.
        var scores = from hardware in rows
                     join result in latest on hardware.Id equals result.HardwareId into matches
                     from result in matches.DefaultIfEmpty()
                     select new { Hardware = hardware, Value = (decimal?)result.Value, result.Rank, Samples = result.SampleCount };
        var ordered = sort switch
        {
            "rank" => scores.OrderBy(x => x.Rank == null).ThenBy(x => x.Rank).ThenBy(x => x.Hardware.Id),
            "samples" => scores.OrderByDescending(x => x.Samples).ThenBy(x => x.Hardware.Id),
            "score-desc" when db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite" => scores.OrderByDescending(x => (double?)x.Value).ThenBy(x => x.Hardware.Id),
            "score-asc" when db.Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite" => scores.OrderBy(x => x.Value == null).ThenBy(x => (double?)x.Value).ThenBy(x => x.Hardware.Id),
            "score-desc" => scores.OrderByDescending(x => x.Value).ThenBy(x => x.Hardware.Id),
            "score-asc" => scores.OrderBy(x => x.Value == null).ThenBy(x => x.Value).ThenBy(x => x.Hardware.Id),
            _ => scores.OrderBy(x => x.Hardware.Model).ThenBy(x => x.Hardware.Id)
        };
        return ordered.Select(x => x.Hardware);
    }
    private IQueryable<Hardware> FullQuery() => VisibleHardware().AsSplitQuery()
        .Include(h => h.Brand).Include(h => h.Manufacturer).Include(h => h.Translations)
        .Include(h => h.Cpu).Include(h => h.Gpu).Include(h => h.Ram).Include(h => h.Ssd)
        .Include(h => h.Benchmarks.Where(r => r.ExternalReferenceId == null
            || !db.BenchmarkResults.Any(newer => newer.ExternalReferenceId == r.ExternalReferenceId && newer.Id > r.Id))).ThenInclude(r => r.Source)
        .Include(h => h.Benchmarks.Where(r => r.ExternalReferenceId == null
            || !db.BenchmarkResults.Any(newer => newer.ExternalReferenceId == r.ExternalReferenceId && newer.Id > r.Id))).ThenInclude(r => r.Metric)
        .Include(h => h.Benchmarks.Where(r => r.ExternalReferenceId == null
            || !db.BenchmarkResults.Any(newer => newer.ExternalReferenceId == r.ExternalReferenceId && newer.Id > r.Id))).ThenInclude(r => r.ExternalReference).ThenInclude(r => r!.PartNumbers);
}
