using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PcBenchmark.Core.Models;

namespace PcBenchmark.Core.Services;

public static class CpuSpecificationMatcher
{
    // Preserve hyphens, digits, revision identifiers and suffixes. Never fuzzy-match a shorter SKU.
    public static string ModelKey(string value) => Regex.Replace(
        value.Replace("®", "").Replace("™", "").Normalize(NormalizationForm.FormKC).Trim(), @"\s+", " ").ToUpperInvariant();
    public static string BrandKey(string value) => ModelKey(value);

    public static CpuMatchDecision Match(CpuIdentity hardware, CpuProductEvidence evidence, DateTimeOffset now)
    {
        if (!ValidProductSource(evidence, now)) return new(CpuMatchStatus.ReviewRequired, "Unverified product source or identity.");
        if (BrandKey(hardware.Brand) != BrandKey(evidence.Brand) || ModelKey(hardware.Model) != ModelKey(evidence.CatalogModel))
            return new(CpuMatchStatus.ReviewRequired, "Full brand/model differs; suffixes and revisions must agree.");
        if (hardware.Segment != CpuSegment.Unknown && hardware.Segment != evidence.Segment)
            return new(CpuMatchStatus.ReviewRequired, "Desktop/mobile/server/embedded segment differs.");
        if (hardware.PartNumbers.Count > 0 && evidence.PartNumbers.Count > 0 &&
            !hardware.PartNumbers.Select(ModelKey).Intersect(evidence.PartNumbers.Select(ModelKey), StringComparer.Ordinal).Any())
            return new(CpuMatchStatus.ReviewRequired, "Manufacturer part numbers conflict; review packaging/variant.");
        return new(CpuMatchStatus.ExactMatch, evidence.PartNumbers.Count == 0
            ? "Verified full brand/model; manufacturer part number not independently verified."
            : "Verified full brand/model and compatible manufacturer part number.");
    }

    public static bool OfficialProductUrl(string brand, string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length > 0 || !uri.IsDefaultPort) return false;
        return BrandKey(brand) switch
        {
            "INTEL" => uri.Host.Equals("www.intel.com", StringComparison.OrdinalIgnoreCase) &&
                (uri.AbsolutePath.StartsWith("/content/www/us/en/products/sku/", StringComparison.Ordinal) ||
                 uri.AbsolutePath.StartsWith("/content/www/us/en/ark/products/", StringComparison.Ordinal)) &&
                !uri.AbsolutePath.Contains("/series/", StringComparison.Ordinal) && uri.AbsolutePath.EndsWith("/specifications.html", StringComparison.Ordinal),
            "AMD" => uri.Host.Equals("www.amd.com", StringComparison.OrdinalIgnoreCase) &&
                uri.AbsolutePath.StartsWith("/en/products/processors/", StringComparison.Ordinal) &&
                uri.AbsolutePath.EndsWith(".html", StringComparison.Ordinal) &&
                uri.AbsolutePath.Split('/').Length >= 8,
            _ => false
        };
    }

    public static bool ValidProductSource(CpuProductEvidence p, DateTimeOffset now) =>
        Enum.IsDefined(p.Segment) && Enum.IsDefined(p.Access) && p.Segment != CpuSegment.Unknown &&
        !string.IsNullOrWhiteSpace(p.ProductName) && !string.IsNullOrWhiteSpace(p.ProductId) &&
        !string.IsNullOrWhiteSpace(p.CatalogModel) && !string.IsNullOrWhiteSpace(p.ReviewNote) &&
        p.PageReadConfirmed && p.IdentityVerified && p.ObservedAt > DateTimeOffset.UnixEpoch && p.ObservedAt <= now &&
        OfficialProductUrl(p.Brand, p.SourceUrl) && ProductIdMatchesUrl(p);

    private static bool ProductIdMatchesUrl(CpuProductEvidence p)
    {
        if (BrandKey(p.Brand) != "INTEL") return true; // AMD OPNs are verified against the page, not encoded in its URL.
        if (!p.ProductId.All(char.IsAsciiDigit)) return false;
        var path = new Uri(p.SourceUrl).AbsolutePath;
        return path.Contains("/products/sku/" + p.ProductId + "/", StringComparison.Ordinal) ||
            path.Contains("/ark/products/" + p.ProductId + "/", StringComparison.Ordinal);
    }

    public static string? ValidateField(CpuProductEvidence product, CpuFieldEvidence field, DateTimeOffset now)
    {
        if (!Enum.IsDefined(field.Field) || !field.Verified || string.IsNullOrWhiteSpace(field.Value) || field.Value.Length > 300 ||
            field.Value.Any(char.IsControl) || string.IsNullOrWhiteSpace(field.SourceLabel) ||
            field.SourceUrl != product.SourceUrl || !OfficialProductUrl(product.Brand, field.SourceUrl) ||
            field.ObservedAt <= DateTimeOffset.UnixEpoch || field.ObservedAt > now)
            return "Missing, invalid or unverified field provenance.";
        var unit = field.Field switch
        {
            CpuField.Cores or CpuField.Threads => "count",
            CpuField.BaseClockGhz or CpuField.BoostClockGhz or CpuField.PerformanceCoreBaseClockGhz or CpuField.EfficiencyCoreBaseClockGhz => "GHz",
            CpuField.TdpWatts or CpuField.ProcessorBasePowerWatts or CpuField.MaximumTurboPowerWatts => "W",
            CpuField.L2CacheMb or CpuField.L3CacheMb or CpuField.SmartCacheMb => "MB",
            _ => null
        };
        if (field.Unit != unit) return "Wrong or unknown unit; no implicit conversion.";
        if (unit != null)
        {
            if (!decimal.TryParse(field.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || value <= 0 ||
                (unit == "count" && (value != decimal.Truncate(value) || value > int.MaxValue)) ||
                (unit == "GHz" && (value >= 1000 || decimal.Round(value, 3) != value)))
                return "Invalid numeric specification or existing schema precision/range exceeded.";
        }
        if (field.Field == CpuField.Socket && field.Value.Length > 40) return "Socket exceeds existing schema length.";
        if (field.Field == CpuField.ReleaseDate)
        {
            var valid = field.DatePrecision switch
            {
                CpuDatePrecision.Day => DateOnly.TryParseExact(field.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                CpuDatePrecision.Month => Regex.IsMatch(field.Value, @"^\d{4}-(0[1-9]|1[0-2])$"),
                CpuDatePrecision.Quarter => Regex.IsMatch(field.Value, @"^\d{4}-Q[1-4]$"),
                CpuDatePrecision.Year => Regex.IsMatch(field.Value, @"^\d{4}$"),
                _ => false
            };
            if (!valid) return "Release date must retain its actual precision; no invented day.";
        }
        else if (field.DatePrecision != null) return "Date precision is only applicable to release dates.";
        return null;
    }

    public static CpuFieldDifference Difference(CpuSpecification? current, CpuFieldEvidence field)
    {
        var currentValue = field.Field switch
        {
            CpuField.Cores => current?.Cores?.ToString(CultureInfo.InvariantCulture),
            CpuField.Threads => current?.Threads?.ToString(CultureInfo.InvariantCulture),
            CpuField.BaseClockGhz => current?.BaseClockGhz?.ToString(CultureInfo.InvariantCulture),
            CpuField.BoostClockGhz => current?.BoostClockGhz?.ToString(CultureInfo.InvariantCulture),
            CpuField.Socket => current?.Socket,
            _ => null
        };
        var represented = field.Field is CpuField.Cores or CpuField.Threads or CpuField.BaseClockGhz or CpuField.BoostClockGhz or CpuField.Socket;
        var same = currentValue == field.Value || (currentValue != null && field.Unit != null &&
            decimal.TryParse(currentValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var a) &&
            decimal.TryParse(field.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var b) && a == b);
        return new(field.Field, currentValue, field.Value,
            !represented ? "SchemaExtensionRequired" : same ? "Unchanged" : currentValue == null ? "ProposedMissingValue" : "ExistingValueConflict", field);
        // TDP/PBP/MTP are never mapped to generic PowerWatts; hybrid P/E base clocks stay distinct.
    }
}
