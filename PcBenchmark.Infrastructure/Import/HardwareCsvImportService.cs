using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Infrastructure.Import;

public sealed class HardwareCsvImportService(PcBenchmarkDbContext db, IMemoryCache cache,
    ILogger<HardwareCsvImportService> logger) : IHardwareCsvImportService
{
    public const string SourceName = "UserBenchmark";
    public const string SourceUrl = "https://www.userbenchmark.com/";
    public static readonly HardwareKind[] SupportedKinds = [HardwareKind.Cpu, HardwareKind.Gpu, HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb];

    private sealed record ExistingHardware(int Id, HardwareKind Kind, string Brand, string Model, string Slug, bool Published);
    private sealed record ExistingReference(long Id, int HardwareId, string IdentityKey, string Fingerprint, string ProductId, string Brand, string Model);
    private sealed class Candidate
    {
        public required UserBenchmarkRow Row { get; init; }
        public HashSet<string> Parts { get; } = new(PartNumberComparer.Instance);
        public HashSet<string> Fingerprints { get; } = [];
        public bool HasMissingPart { get; set; }
        public bool ConflictingPart { get; set; }
    }
    private sealed class InputFile : IAsyncDisposable
    {
        public required FileStream Stream { get; init; }
        public required UserBenchmarkCsvReader Reader { get; init; }
        public required CsvFileInspection Inspection { get; init; }
        public ValueTask DisposeAsync() => Stream.DisposeAsync();
    }
    private sealed record ActionRow(UserBenchmarkRow Row, string Slug, int? HardwareId, string Status, Candidate Candidate);

    public async Task<CsvImportReport> RunAsync(CsvImportOptions options, ICsvImportReportSink sink, CancellationToken ct)
    {
        if (options.BatchSize is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(options), "BatchSize must be 1..1000.");
        if (!options.DryRun && !options.ConfirmImport) throw new InvalidOperationException("Real import requires explicit confirmation.");
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Use a dedicated, clean import DbContext.");
        var report = new CsvImportReport { DryRun = options.DryRun };
        var files = new List<InputFile>();
        var candidates = new Dictionary<string, Candidate>();
        try
        {
            // All six files are opened read-only and locked against modification for the whole run.
            // Preflight finishes for every file before any database write is permitted.
            foreach (var kind in SupportedKinds)
            {
                var name = $"{kind.ToString().ToUpperInvariant()}_UserBenchmarks.csv";
                var path = Path.Combine(Path.GetFullPath(options.InputDirectory), name);
                if (!File.Exists(path)) throw new FileNotFoundException($"Required CSV is missing: {name}", path);
                var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                try
                {
                    var reader = await UserBenchmarkCsvReader.CreateAsync(stream, ct);
                    stream.Position = 0;
                    var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant();
                    var count = 0;
                    await foreach (var parsed in reader.ReadAsync(stream, kind, ct))
                    {
                        count++;
                        if (parsed.Value is not { } row) continue;
                        if (!candidates.TryGetValue(row.IdentityKey, out var candidate))
                            candidates[row.IdentityKey] = candidate = new() { Row = row };
                        candidate.Fingerprints.Add(row.Fingerprint);
                        if (row.PartNumber != null) candidate.Parts.Add(row.PartNumber);
                        else candidate.HasMissingPart = true;
                    }
                    var inspection = new CsvFileInspection(name, kind, count, reader.EncodingName, reader.HasBom, reader.Delimiter,
                        reader.Headers, hash);
                    files.Add(new() { Stream = stream, Reader = reader, Inspection = inspection });
                    report.Files.Add(inspection);
                    report.RowsByKind[kind] = count;
                }
                catch (Exception ex) when (ex is InvalidDataException or System.Text.DecoderFallbackException)
                { await stream.DisposeAsync(); throw new InvalidDataException($"{name}: {ex.Message}", ex); }
                catch { await stream.DisposeAsync(); throw; }
            }
            report.CandidateIdentities = candidates.Count;
            report.SchemaReady = await SchemaReadyAsync(ct);
            if (!options.DryRun && !report.SchemaReady)
                throw new InvalidOperationException("AddHardwareCsvImportSupport must be applied manually before importing.");
            // Projections only use original columns: dry run also works before the migration is applied.
            var hardware = await db.Hardware.AsNoTracking().Select(h => new ExistingHardware(h.Id, h.Kind, h.Brand.Name, h.Model, h.Slug, h.IsPublished)).ToListAsync(ct);
            report.BaselineCounts["Hardware"] = hardware.Count;
            report.BaselineCounts["Brands"] = await db.Brands.CountAsync(ct);
            report.BaselineCounts["Manufacturers"] = await db.Manufacturers.CountAsync(ct);
            report.BaselineCounts["BenchmarkSources"] = await db.BenchmarkSources.CountAsync(ct);
            report.BaselineCounts["BenchmarkMetrics"] = await db.BenchmarkMetrics.CountAsync(ct);
            report.BaselineCounts["BenchmarkResults"] = await db.BenchmarkResults.CountAsync(ct);
            if (db.Database.IsSqlServer()) report.DatabaseIndexes.AddRange(await ReadIndexesAsync(ct));
            var sources = await db.BenchmarkSources.AsNoTracking().Where(s => s.Name == SourceName).ToListAsync(ct);
            if (sources.Any(s => s.ReferenceUrl != SourceUrl)) throw new InvalidDataException("Existing UserBenchmark source URL conflicts with the adapter.");
            var sourceId = sources.SingleOrDefault()?.Id;
            var refs = report.SchemaReady && sourceId != null
                ? await db.HardwareExternalReferences.AsNoTracking().Where(r => r.SourceId == sourceId)
                    .Select(r => new ExistingReference(r.Id, r.HardwareId, r.IdentityKey, r.LastFingerprint, r.ProviderProductId, r.NormalizedBrand, r.NormalizedModel)).ToListAsync(ct)
                : [];
            var parts = report.SchemaReady && sourceId != null
                ? await db.HardwarePartNumbers.AsNoTracking().Where(p => p.ExternalReference.SourceId == sourceId)
                    .Select(p => new { p.ExternalReference.IdentityKey, p.NormalizedValue }).ToListAsync(ct)
                : [];
            var referenceMap = refs.ToDictionary(r => r.IdentityKey);
            var partsByIdentity = parts.GroupBy(p => p.IdentityKey).ToDictionary(g => g.Key,
                g => g.Select(p => p.NormalizedValue).ToHashSet(PartNumberComparer.Instance));
            var hardwareMap = hardware.ToDictionary(h => h.Id);
            var existingModelKeys = hardware.Select(h => HardwareNormalization.ModelKey(h.Kind, HardwareNormalization.Brand(h.Brand), HardwareNormalization.Clean(h.Model))).ToHashSet();
            var partOwners = new Dictionary<string, HashSet<string>>();
            void OwnPart(string key, string identity)
            { if (!partOwners.TryGetValue(key, out var owners)) partOwners[key] = owners = []; owners.Add(identity); }
            foreach (var candidate in candidates.Values)
                foreach (var part in candidate.Parts)
                    OwnPart($"{candidate.Row.Kind}:{candidate.Row.Brand.ToUpperInvariant()}:{HardwareNormalization.PartKey(part)}", candidate.Row.IdentityKey);
            foreach (var p in parts)
            {
                if (candidates.TryGetValue(p.IdentityKey, out var c)) c.Parts.Add(p.NormalizedValue);
                var r = referenceMap[p.IdentityKey];
                if (hardwareMap.TryGetValue(r.HardwareId, out var h)) OwnPart($"{h.Kind}:{r.Brand.ToUpperInvariant()}:{HardwareNormalization.PartKey(p.NormalizedValue)}", p.IdentityKey);
            }
            foreach (var candidate in candidates.Values)
                candidate.ConflictingPart = candidate.Parts.Any(part => partOwners.TryGetValue($"{candidate.Row.Kind}:{candidate.Row.Brand.ToUpperInvariant()}:{HardwareNormalization.PartKey(part)}", out var owners) && owners.Count > 1);
            report.DatabaseBaseline = report.SchemaReady ? "Existing database including import schema (read-only baseline)" : "Existing database; import migration pending (read-only baseline)";
            var slugs = hardware.Select(h => h.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var seenRows = new HashSet<string>();
            var planned = new Dictionary<string, ActionRow>();
            var committedTargets = new Dictionary<string, int>();
            var productGroups = candidates.Values.GroupBy(c => c.Row.ProviderProductId).ToDictionary(g => g.Key, g => g.Count());
            foreach (var file in files)
            {
                var pendingReports = new List<CsvRowReport>(options.BatchSize);
                var actions = new List<ActionRow>(options.BatchSize);
                await foreach (var parsed in file.Reader.ReadAsync(file.Stream, file.Inspection.Kind, ct))
                {
                    report.TotalRows++;
                    if (parsed.Value is not { } row)
                    {
                        report.InvalidRows++;
                        pendingReports.Add(new(file.Inspection.FileName, parsed.Line, "Invalid", null, null, null, null, null, parsed.Error));
                    }
                    else
                    {
                        var c = candidates[row.IdentityKey];
                        var known = referenceMap.GetValueOrDefault(row.IdentityKey);
                        var knownParts = partsByIdentity.GetValueOrDefault(row.IdentityKey) ?? [];
                        var relationshipAlreadyKnown = known != null && c.Parts.All(p => knownParts.Contains(p));
                        string? review = c.Fingerprints.Count > 1 ? "Conflicting scores/ranks/samples/URLs for one identity; correct the source rows." : null;
                        if (c.ConflictingPart) review = "Part number belongs to multiple source identities; manual reconciliation required.";
                        var approved = options.ReviewedIdentityKeys?.Contains(row.IdentityKey) == true;
                        if (!approved && !relationshipAlreadyKnown && (c.Parts.Count > 1 || (c.Parts.Count > 0 && c.HasMissingPart)))
                            review ??= "Multiple or missing part numbers within a source identity; confirm that technical variants are equivalent.";
                        if (known == null && existingModelKeys.Contains(HardwareNormalization.ModelKey(row.Kind, row.Brand, row.Model)))
                            review ??= "Same brand/model exists without a matching external reference; manual mapping required.";
                        var rowHash = HardwareNormalization.Hash($"{row.Fingerprint}\u001f{(row.PartNumber == null ? null : HardwareNormalization.PartKey(row.PartNumber))}");
                        if (!seenRows.Add(rowHash))
                        {
                            report.DuplicateRows++;
                            var target = planned.GetValueOrDefault(row.IdentityKey);
                            pendingReports.Add(new(file.Inspection.FileName, parsed.Line, "Duplicate", row.IdentityKey, row.ProviderProductId,
                                target?.Slug, target?.HardwareId, row.PartNumber, "Exact duplicate row; see the first occurrence of this identity."));
                        }
                        else if (review != null)
                        {
                            report.ReviewRows++;
                            pendingReports.Add(new(file.Inspection.FileName, parsed.Line, "Review", row.IdentityKey, row.ProviderProductId,
                                known == null ? null : hardwareMap[known.HardwareId].Slug, known?.HardwareId, row.PartNumber, review));
                        }
                        else if (planned.TryGetValue(row.IdentityKey, out var previous))
                        {
                            pendingReports.Add(new(file.Inspection.FileName, parsed.Line, "RelatedPartNumber", row.IdentityKey, row.ProviderProductId,
                                previous.Slug, previous.HardwareId, row.PartNumber, "Reviewed part-number relationship; same planned hardware."));
                        }
                        else
                        {
                            var slug = known == null ? HardwareNormalization.Slug(row) : hardwareMap[known.HardwareId].Slug;
                            string? warning = productGroups[row.ProviderProductId] > 1
                                ? "Source URL/product ID is shared by different models; identities remain separate." : null;
                            if (known == null && !slugs.Add(slug))
                            {
                                report.SlugCollisions++;
                                slug = $"{slug}-{row.IdentityKey}";
                                if (slug.Length > 180) slug = $"{slug[..115]}-{row.IdentityKey}";
                                if (!slugs.Add(slug)) throw new InvalidDataException("Cannot safely resolve a deterministic slug collision.");
                                warning = "Slug collision resolved with a stable identity suffix.";
                            }
                            var status = known == null ? "New" : known.Fingerprint != row.Fingerprint || c.Parts.Any(p => !knownParts.Contains(p))
                                || (options.PublishReviewed && !hardwareMap[known.HardwareId].Published) ? "Update" : "Unchanged";
                            var action = new ActionRow(row, slug, known?.HardwareId, status, c);
                            planned.Add(row.IdentityKey, action);
                            if (status == "Unchanged") report.UnchangedRows++;
                            else actions.Add(action);
                            pendingReports.Add(new(file.Inspection.FileName, parsed.Line, status, row.IdentityKey, row.ProviderProductId,
                                slug, known?.HardwareId, row.PartNumber, warning));
                        }
                    }
                    if (pendingReports.Count >= options.BatchSize)
                    {
                        if (!await FlushAsync(file.Inspection, actions, pendingReports, committedTargets, report, options, sink, ct)) return report;
                        actions.Clear(); pendingReports.Clear();
                    }
                }
                if (!await FlushAsync(file.Inspection, actions, pendingReports, committedTargets, report, options, sink, ct)) return report;
            }
            return report;
        }
        finally { foreach (var file in files) await file.DisposeAsync(); }
    }

    private async Task<bool> SchemaReadyAsync(CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var wasOpen = connection.State == ConnectionState.Open;
        if (!wasOpen) await connection.OpenAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = db.Database.IsSqlServer()
                ? "SELECT CASE WHEN OBJECT_ID(N'HardwareExternalReferences', N'U') IS NOT NULL AND OBJECT_ID(N'HardwarePartNumbers', N'U') IS NOT NULL AND OBJECT_ID(N'BenchmarkImportBatches', N'U') IS NOT NULL AND COL_LENGTH(N'BenchmarkResults', N'ObservedAt') IS NOT NULL THEN 1 ELSE 0 END"
                : "SELECT CASE WHEN (SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('HardwareExternalReferences','HardwarePartNumbers','BenchmarkImportBatches')) = 3 THEN 1 ELSE 0 END";
            return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1;
        }
        finally { if (!wasOpen) await connection.CloseAsync(); }
    }

    private async Task<List<CsvDatabaseIndex>> ReadIndexesAsync(CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var wasOpen = connection.State == ConnectionState.Open;
        if (!wasOpen) await connection.OpenAsync(ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT t.name, i.name, i.is_unique, i.filter_definition FROM sys.indexes i JOIN sys.tables t ON i.object_id=t.object_id WHERE i.name IS NOT NULL AND t.name IN ('Hardware','Brands','Manufacturers','BenchmarkSources','BenchmarkMetrics','BenchmarkResults','HardwareExternalReferences','HardwarePartNumbers','BenchmarkImportBatches') ORDER BY t.name,i.name";
            await using var reader = await command.ExecuteReaderAsync(ct);
            var indexes = new List<CsvDatabaseIndex>();
            while (await reader.ReadAsync(ct))
                indexes.Add(new(reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
            return indexes;
        }
        finally { if (!wasOpen) await connection.CloseAsync(); }
    }

    private async Task<bool> FlushAsync(CsvFileInspection file, List<ActionRow> actions, List<CsvRowReport> rows,
        Dictionary<string, int> committedTargets, CsvImportReport report, CsvImportOptions options, ICsvImportReportSink sink, CancellationToken ct)
    {
        Dictionary<string, int> imported = [];
        if (!options.DryRun && actions.Count > 0)
        {
            try
            {
                imported = await PersistAsync(file, actions, rows, options, ct);
                foreach (var target in imported) committedTargets[target.Key] = target.Value;
                report.CommittedBatches++;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                report.FailedBatches++;
                // Do not log exception text: connection/provider messages may contain sensitive configuration.
                logger.LogError("CSV batch rolled back. File {File}, lines {First}-{Last}, error type {ErrorType}",
                    file.FileName, rows[0].Line, rows[^1].Line, ex.GetType().Name);
                foreach (var row in rows)
                    await sink.WriteAsync(row with { Status = "BatchFailed", Message = $"Atomic batch rolled back ({ex.GetType().Name}); earlier committed batches remain intact." }, ct);
                return false;
            }
        }
        report.NewHardware += actions.Count(a => a.Status == "New");
        report.UpdatedHardware += actions.Count(a => a.Status == "Update");
        foreach (var row in rows)
            await sink.WriteAsync(committedTargets.TryGetValue(row.IdentityKey ?? "", out var id) ? row with { HardwareId = id } : row, ct);
        return true;
    }

    private async Task<Dictionary<string, int>> PersistAsync(CsvFileInspection file, List<ActionRow> actions,
        List<CsvRowReport> rows, CsvImportOptions options, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var source = await db.BenchmarkSources.SingleOrDefaultAsync(s => s.Name == SourceName, ct);
            if (source == null) { source = new() { Name = SourceName, ReferenceUrl = SourceUrl }; db.BenchmarkSources.Add(source); }
            else if (source.ReferenceUrl != SourceUrl) throw new InvalidDataException("Source registration conflict.");
            var metricKey = $"userbenchmark-{file.Kind.ToString().ToLowerInvariant()}-csv-aggregate";
            var metric = await db.BenchmarkMetrics.SingleOrDefaultAsync(m => m.Key == metricKey, ct);
            if (metric == null)
            {
                metric = new() { Key = metricKey, Name = $"UserBenchmark {file.Kind} CSV aggregate", MeasurementType = "Unverified provider CSV aggregate",
                    Unit = null, HardwareKind = file.Kind, HigherIsBetter = true };
                db.BenchmarkMetrics.Add(metric);
            }
            else if (metric.HardwareKind != file.Kind || metric.Unit != null || metric.MeasurementType != "Unverified provider CSV aggregate")
                throw new InvalidDataException("Reserved UserBenchmark metric conflicts with its unverified definition.");
            var batch = new BenchmarkImportBatch { Source = source, FileName = file.FileName, FileSha256 = file.Sha256,
                EncodingName = file.Encoding, Delimiter = file.Delimiter, ImportedAt = now,
                FirstLine = rows[0].Line, LastLine = rows[^1].Line, ChangedRows = actions.Count };
            db.BenchmarkImportBatches.Add(batch);
            var names = actions.Select(a => a.Row.Brand).Distinct().ToArray();
            var brands = await db.Brands.Where(b => names.Contains(b.Name)).ToListAsync(ct);
            var brandMap = brands.ToDictionary(b => b.Name, StringComparer.OrdinalIgnoreCase);
            var identities = actions.Select(a => a.Row.IdentityKey).ToArray();
            var references = await db.HardwareExternalReferences.Include(r => r.PartNumbers).Include(r => r.Hardware)
                .Where(r => r.Source.Name == SourceName && identities.Contains(r.IdentityKey)).ToDictionaryAsync(r => r.IdentityKey, ct);
            var result = new Dictionary<string, HardwareExternalReference>();
            foreach (var action in actions)
            {
                var row = action.Row;
                if (!brandMap.TryGetValue(row.Brand, out var brand))
                { brand = new() { Name = row.Brand }; brandMap.Add(row.Brand, brand); db.Brands.Add(brand); }
                if (!references.TryGetValue(row.IdentityKey, out var reference))
                {
                    if (action.HardwareId != null) throw new DBConcurrencyException("External reference changed after preflight.");
                    var hardware = new Hardware { Brand = brand, Model = row.Model, Kind = row.Kind, Slug = action.Slug,
                        IsPublished = options.PublishReviewed, UpdatedAt = now, Manufacturer = null };
                    reference = new() { Hardware = hardware, Source = source, IdentityKey = row.IdentityKey,
                        ProviderProductId = row.ProviderProductId, NormalizedBrand = row.Brand, NormalizedModel = row.Model,
                        SourceUrl = row.Url, LastFingerprint = "", FirstSeenAt = now, LastSeenAt = now };
                    db.HardwareExternalReferences.Add(reference);
                }
                else if (action.HardwareId != reference.HardwareId) throw new DBConcurrencyException("Identity changed after preflight.");
                if (reference.LastFingerprint != row.Fingerprint)
                {
                    var measurement = new BenchmarkResult { ExternalReference = reference, ImportBatch = batch,
                        HardwareId = reference.HardwareId, Source = source, Metric = metric, Value = row.Benchmark,
                        Rank = row.Rank, SampleCount = row.Samples, MeasuredAt = null, ObservedAt = now, UpdatedAt = now,
                        IsComparable = false, Scenario = "CSV aggregate; conditions not supplied", MethodologyVersion = "Not supplied by CSV" };
                    // The existing Hardware.Benchmarks relationship propagates generated hardware IDs.
                    reference.Hardware.Benchmarks.Add(measurement);
                    db.BenchmarkResults.Add(measurement);
                    reference.LastFingerprint = row.Fingerprint;
                    reference.SourceUrl = row.Url;
                }
                foreach (var part in action.Candidate.Parts)
                    if (!reference.PartNumbers.Any(p => HardwareNormalization.PartKey(p.NormalizedValue) == HardwareNormalization.PartKey(part)))
                        reference.PartNumbers.Add(new() { Value = part, NormalizedValue = HardwareNormalization.PartKey(part) });
                reference.LastSeenAt = now;
                reference.Hardware.UpdatedAt = now;
                if (options.PublishReviewed) reference.Hardware.IsPublished = true;
                result[row.IdentityKey] = reference;
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            foreach (var kind in actions.Select(a => a.Row.Kind).Distinct())
            { cache.Remove($"catalog:{kind}"); cache.Remove($"catalog:{kind}:development"); cache.Remove($"catalog:{kind}:public"); }
            return result.ToDictionary(r => r.Key, r => r.Value.HardwareId);
        }
        catch { await transaction.RollbackAsync(CancellationToken.None); throw; }
        finally { db.ChangeTracker.Clear(); }
    }
}
