using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Import;

namespace PcBenchmark.Infrastructure.Services;

public sealed record CpuDatasetMatchRow(CpuIdentity Hardware, CpuMatchStatus Status, string Reason,
    string PlatformCheck, IReadOnlyList<CpuDatasetProduct> Candidates, IReadOnlyList<CpuFieldDifference> PotentialDifferences);
public sealed record CpuDatasetDryRunReport(CpuDatasetSnapshot Dataset, CpuDatabaseAudit Before, CpuDatabaseAudit After,
    bool DatabaseUnchanged, int TotalSqlCpus, int ExactMatch, int ReviewRequired, int NotFound,
    IReadOnlyDictionary<string, int> PotentialMissingFields, IReadOnlyDictionary<string, int> MissingExistingFields,
    IReadOnlyList<CpuDatasetMatchRow> Rows, IReadOnlyList<string> UnmatchedSourceCpuIds,
    int SafelyImportableHardwareCount = 0, int SavedRows = 0, bool ImportSupported = false,
    string RightsStatus = "UpstreamRightsUnverified", string Mode = "ReadOnlyDatasetAnalysis");

public sealed partial class CpuSpecificationAnalysis
{
    // Reuses the existing DB audit and field diff implementation; never bypasses manufacturer evidence validation.
    public async Task<CpuDatasetDryRunReport> RunDatasetAsync(CpuDatasetSnapshot dataset, CancellationToken ct = default)
    {
        var before = await AuditAsync(ct);
        var cpus = await db.Hardware.AsNoTracking().Where(h => h.Kind == HardwareKind.Cpu)
            .Include(h => h.Brand).Include(h => h.Cpu).OrderBy(h => h.Id).ToListAsync(ct);
        var parts = await db.HardwarePartNumbers.AsNoTracking().Where(p => p.ExternalReference.Hardware.Kind == HardwareKind.Cpu)
            .Select(p => new { p.ExternalReference.HardwareId, p.Value }).ToListAsync(ct);
        var partIndex = parts.ToLookup(p => p.HardwareId, p => p.Value);
        var duplicateTargets = cpus.GroupBy(h => (CpuSpecificationMatcher.BrandKey(h.Brand.Name), CpuSpecificationMatcher.ModelKey(h.Model)))
            .Where(g => g.Count() > 1).SelectMany(g => g.Select(h => h.Id)).ToHashSet();
        var rows = new List<CpuDatasetMatchRow>();
        foreach (var h in cpus)
        {
            ct.ThrowIfCancellationRequested();
            var identity = new CpuIdentity(h.Id, h.Brand.Name, h.Model, partIndex[h.Id].ToArray(), CpuDatasetIdentity.Segment(h.Model));
            var branded = dataset.Cpus.Where(p => CpuSpecificationMatcher.BrandKey(p.Brand) == CpuSpecificationMatcher.BrandKey(h.Brand.Name)).ToArray();
            var exact = branded.Where(p => CpuSpecificationMatcher.ModelKey(p.Model) == CpuSpecificationMatcher.ModelKey(h.Model)).ToArray();
            var number = CpuDatasetIdentity.ModelNumber(h.Model);
            var candidates = exact.Length > 0 ? exact : branded.Where(p => number != null && CpuDatasetIdentity.ModelNumber(p.Model) == number &&
                CpuDatasetIdentity.FamilyKey(p.Model) == CpuDatasetIdentity.FamilyKey(h.Model)).ToArray();
            var status = candidates.Length == 0 ? CpuMatchStatus.NotFound : CpuMatchStatus.ReviewRequired;
            var reason = candidates.Length == 0 ? "No candidate in this local CPU dataset." : "Model-number suggestion only; suffix or full model differs.";
            var platform = identity.Segment == CpuSegment.Mobile ? "SQL mobile model; source declares desktop." :
                h.Cpu?.Socket != null ? "SQL socket available for comparison." : "SQL platform unknown; no mobile marker; source desktop scope only.";
            IReadOnlyList<CpuFieldDifference> differences = [];
            if (exact.Length == 1 && !duplicateTargets.Contains(h.Id))
            {
                var p = exact[0];
                var partConflict = identity.PartNumbers.Count > 0 && p.PartNumbers.Count > 0 &&
                    !identity.PartNumbers.Select(CpuSpecificationMatcher.ModelKey).Intersect(p.PartNumbers.Select(CpuSpecificationMatcher.ModelKey)).Any();
                if (identity.Segment == CpuSegment.Mobile || (h.Cpu?.Socket != null && p.Socket != null &&
                    CpuSpecificationMatcher.ModelKey(h.Cpu.Socket) != CpuSpecificationMatcher.ModelKey(p.Socket)))
                    reason = "Mobile/desktop or socket platform conflict.";
                else if (partConflict) reason = "Manufacturer part number conflict.";
                else if (p.Issues.Count > 0) reason = "Invalid dataset field/platform/date; review required.";
                else
                {
                    status = CpuMatchStatus.ExactMatch;
                    reason = "Exact dataset brand/full model; technical claims and upstream rights unverified; source MPN absent unless supplied.";
                    differences = p.Fields.Select(f =>
                    {
                        var diff = CpuSpecificationMatcher.Difference(h.Cpu, f);
                        return diff with { Decision = diff.Decision == "ProposedMissingValue" ? "UnverifiedPotentialMissingValue" : diff.Decision };
                    }).ToArray();
                }
            }
            else if (exact.Length > 0) reason = "Duplicate dataset identity or duplicate SQL identity; no automatic merge.";
            rows.Add(new(identity, status, reason, platform, candidates, differences));
        }
        var after = await AuditAsync(ct);
        var potential = Enum.GetValues<CpuField>().Where(f => f is CpuField.Cores or CpuField.Threads or CpuField.BaseClockGhz or CpuField.BoostClockGhz or CpuField.Socket)
            .ToDictionary(f => f.ToString(), f => rows.Sum(r => r.PotentialDifferences.Count(d => d.Field == f && d.Decision == "UnverifiedPotentialMissingValue")));
        potential["PowerWatts"] = 0;
        var missing = new Dictionary<string, int>
        {
            ["Cores"] = cpus.Count(h => h.Cpu?.Cores == null), ["Threads"] = cpus.Count(h => h.Cpu?.Threads == null),
            ["BaseClockGhz"] = cpus.Count(h => h.Cpu?.BaseClockGhz == null), ["BoostClockGhz"] = cpus.Count(h => h.Cpu?.BoostClockGhz == null),
            ["Socket"] = cpus.Count(h => h.Cpu?.Socket == null), ["PowerWatts"] = cpus.Count(h => h.Cpu?.PowerWatts == null)
        };
        var matched = rows.Where(r => r.Status == CpuMatchStatus.ExactMatch).SelectMany(r => r.Candidates.Select(c => c.Id)).ToHashSet();
        return new(dataset, before, after, before == after, cpus.Count, rows.Count(r => r.Status == CpuMatchStatus.ExactMatch),
            rows.Count(r => r.Status == CpuMatchStatus.ReviewRequired), rows.Count(r => r.Status == CpuMatchStatus.NotFound), potential, missing, rows,
            dataset.Cpus.Where(p => !matched.Contains(p.Id)).Select(p => p.Id).ToArray());
    }
}
