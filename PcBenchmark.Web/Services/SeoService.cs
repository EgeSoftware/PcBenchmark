using System.Globalization;
using Microsoft.Extensions.Options;

namespace PcBenchmark.Web.Services;

public sealed record Breadcrumb(string Label, string? Url);
public sealed record SeoPage(string Title, string Description, string? Canonical, bool Indexable,
    IReadOnlyList<Breadcrumb> Breadcrumbs, string? StructuredData, string? TurkishUrl, string? EnglishUrl);

public sealed class SeoService(IOptions<SiteOptions> options)
{
    public string? BaseUrl => Uri.TryCreate(options.Value.BaseUrl, UriKind.Absolute, out var uri)
        && uri.Scheme == "https" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
        && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath == "/" ? uri.GetLeftPart(UriPartial.Authority) : null;
    public string? Absolute(string path) => BaseUrl is { } root && path.StartsWith('/') && !path.StartsWith("//") ? root + path : null;
    public SeoPage Create(string title, string description, string path, bool hasContent,
        IReadOnlyList<Breadcrumb>? breadcrumbs = null, object? structuredData = null)
    {
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var localizedPath = path == $"/{culture}" || path.StartsWith($"/{culture}/", StringComparison.Ordinal);
        var suffix = localizedPath ? path[(culture.Length + 1)..] : "";
        return new(title, description, Absolute(path), hasContent && BaseUrl is not null, breadcrumbs ?? [],
            structuredData is null ? null : System.Text.Json.JsonSerializer.Serialize(structuredData),
            localizedPath ? Absolute("/tr" + suffix) : null, localizedPath ? Absolute("/en" + suffix) : null);
    }
}
