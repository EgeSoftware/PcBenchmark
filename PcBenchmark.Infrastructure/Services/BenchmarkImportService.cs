using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Services;

public sealed class BenchmarkImportService(PcBenchmarkDbContext db, IMemoryCache cache) : IBenchmarkImportService
{
    public async Task<ImportReport> ImportAsync(IBenchmarkImportReader reader, Stream input, CancellationToken cancellationToken)
    {
        var source = await db.BenchmarkSources.SingleOrDefaultAsync(s => s.Name == reader.SourceName, cancellationToken)
            ?? throw new InvalidDataException("Register a reviewed benchmark source before importing.");
        var rows = new List<BenchmarkImportRow>();
        await foreach (var row in reader.ReadAsync(input, cancellationToken).WithCancellation(cancellationToken))
        {
            if (rows.Count >= 1000) throw new InvalidDataException("Import batches are limited to 1000 rows.");
            if (string.IsNullOrWhiteSpace(row.HardwareSlug) || row.HardwareSlug.Length > 180
                || string.IsNullOrWhiteSpace(row.MetricKey) || row.MetricKey.Length > 100
                || string.IsNullOrWhiteSpace(row.Scenario) || row.Scenario.Length > 160
                || string.IsNullOrWhiteSpace(row.MethodologyVersion) || row.MethodologyVersion.Length > 80
                || row.Value < 0 || row.Value > 99999999999999.9999m || row.SampleCount <= 0
                || row.MeasuredAt < DateTimeOffset.UnixEpoch || row.MeasuredAt > DateTimeOffset.UtcNow)
                throw new InvalidDataException("Invalid measurement, sample count, timestamp or provenance.");
            rows.Add(row);
        }
        if (rows.Count == 0) return new(0, 0);
        if (rows.DistinctBy(r => (r.HardwareSlug, r.MetricKey, r.Scenario, r.MethodologyVersion, r.MeasuredAt)).Count() != rows.Count)
            throw new InvalidDataException("Duplicate measurements in the same batch.");
        var slugs = rows.Select(r => r.HardwareSlug).Distinct().ToArray();
        var hardware = await db.Hardware.Where(h => slugs.Contains(h.Slug)).ToDictionaryAsync(h => h.Slug, cancellationToken);
        var keys = rows.Select(r => r.MetricKey).Distinct().ToArray();
        var metrics = await db.BenchmarkMetrics.Where(m => keys.Contains(m.Key)).ToDictionaryAsync(m => m.Key, cancellationToken);
        foreach (var row in rows)
            if (!hardware.TryGetValue(row.HardwareSlug, out var h) || !metrics.TryGetValue(row.MetricKey, out var m) || h.Kind != m.HardwareKind)
                throw new InvalidDataException("Unknown hardware/metric or hardware category mismatch.");
        var ids = hardware.Values.Select(h => h.Id).ToArray();
        var existing = (await db.BenchmarkResults.Where(r => r.SourceId == source.Id && ids.Contains(r.HardwareId)).ToListAsync(cancellationToken))
            .ToDictionary(r => (r.HardwareId, r.MetricId, r.Scenario, r.MethodologyVersion, r.MeasuredAt));
        var inserted = 0;
        var updated = 0;
        foreach (var row in rows)
        {
            var h = hardware[row.HardwareSlug];
            var metric = metrics[row.MetricKey];
            var key = (h.Id, metric.Id, row.Scenario, row.MethodologyVersion, row.MeasuredAt);
            if (!existing.TryGetValue(key, out var result))
            {
                result = new BenchmarkResult { HardwareId = h.Id, SourceId = source.Id, MetricId = metric.Id,
                    Scenario = row.Scenario, MethodologyVersion = row.MethodologyVersion, MeasuredAt = row.MeasuredAt };
                db.BenchmarkResults.Add(result);
                inserted++;
            }
            else updated++;
            result.Value = row.Value;
            result.SampleCount = row.SampleCount;
            result.UpdatedAt = DateTimeOffset.UtcNow;
            h.UpdatedAt = result.UpdatedAt;
        }
        // SaveChanges uses one transaction: a failed batch never leaves partial measurements.
        await db.SaveChangesAsync(cancellationToken);
        foreach (var kind in hardware.Values.Select(h => h.Kind).Distinct())
        { cache.Remove($"catalog:{kind}"); cache.Remove($"catalog:{kind}:development"); cache.Remove($"catalog:{kind}:public"); }
        return new(inserted, updated);
    }
}
