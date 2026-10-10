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
    public Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<Hardware?>(null); }
    public Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<ComparisonLink>>([]); }
    public Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Hardware>>([]); }
}

public sealed class HardwareCatalog(PcBenchmarkDbContext db, IMemoryCache cache, ILogger<HardwareCatalog> logger) : IHardwareCatalog
{
    public async Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var term = query?.Trim();
        if (term?.Length > 100) term = term[..100];
        // Cache bounded category lists only; user-generated search terms do not grow the cache.
        var key = $"catalog:{kind}";
        if (string.IsNullOrEmpty(term) && cache.TryGetValue<CatalogPage>(key, out var cached) && cached is not null) return cached;
        try
        {
            var rows = db.Hardware.AsNoTracking().Where(h => h.IsPublished && h.Kind == kind);
            if (!string.IsNullOrEmpty(term)) rows = rows.Where(h => h.Model.Contains(term) || h.Brand.Name.Contains(term));
            var items = await rows.OrderBy(h => h.Brand.Name).ThenBy(h => h.Model).Take(100)
                .Select(h => new HardwareOption(h.Id, h.Slug, h.Brand.Name + " " + h.Model, h.Kind)).ToListAsync(cancellationToken);
            var page = new CatalogPage(CatalogAvailability.Available, items);
            if (string.IsNullOrEmpty(term)) cache.Set(key, page, TimeSpan.FromMinutes(2));
            return page;
        }
        catch (SqlException ex) { logger.LogError(ex, "Hardware catalog query failed for {Kind}", kind); return new(CatalogAvailability.Unavailable, []); }
    }
    public async Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken) =>
        await FullQuery().SingleOrDefaultAsync(h => h.IsPublished && h.Kind == kind && h.Slug == slug, cancellationToken);
    public async Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.PopularComparisons.AsNoTracking()
                .Where(p => p.IsPublished && p.Left.IsPublished && p.Right.IsPublished && p.Left.Kind == p.Right.Kind
                    && (p.Left.Kind == HardwareKind.Cpu || p.Left.Kind == HardwareKind.Gpu)
                    && p.Left.Benchmarks.Any() && p.Right.Benchmarks.Any())
                .OrderBy(p => p.SortOrder).Take(6)
                .Select(p => new ComparisonLink(new(p.Left.Id, p.Left.Slug, p.Left.Brand.Name + " " + p.Left.Model, p.Left.Kind),
                    new(p.Right.Id, p.Right.Slug, p.Right.Brand.Name + " " + p.Right.Model, p.Right.Kind))).ToListAsync(cancellationToken);
        }
        catch (SqlException ex) { logger.LogError(ex, "Popular comparison query failed"); return []; }
    }
    public async Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken) =>
        await db.Hardware.AsNoTracking().Where(h => h.IsPublished && (h.Kind == HardwareKind.Cpu || h.Kind == HardwareKind.Gpu)
            && (h.Benchmarks.Any() || (h.Cpu != null && (h.Cpu.Cores != null || h.Cpu.Threads != null || h.Cpu.BaseClockGhz != null
                || h.Cpu.BoostClockGhz != null || h.Cpu.PowerWatts != null || !string.IsNullOrWhiteSpace(h.Cpu.Socket)))
                || (h.Gpu != null && (h.Gpu.VramGb != null || h.Gpu.MemoryBusBits != null || h.Gpu.PowerWatts != null
                    || !string.IsNullOrWhiteSpace(h.Gpu.MemoryType)))))
            .OrderBy(h => h.Id).Take(24998)
            .Select(h => new Hardware { Id = h.Id, Slug = h.Slug, Model = h.Model, Kind = h.Kind, UpdatedAt = h.UpdatedAt })
            .ToListAsync(cancellationToken);
    private IQueryable<Hardware> FullQuery() => db.Hardware.AsNoTracking().AsSplitQuery()
        .Include(h => h.Brand).Include(h => h.Manufacturer).Include(h => h.Translations)
        .Include(h => h.Cpu).Include(h => h.Gpu).Include(h => h.Ram).Include(h => h.Ssd).Include(h => h.Motherboard)
        .Include(h => h.Benchmarks).ThenInclude(r => r.Source)
        .Include(h => h.Benchmarks).ThenInclude(r => r.Metric);
}
