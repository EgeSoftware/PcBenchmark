namespace PcBenchmark.Infrastructure.Services;

// IsPublished means reviewed catalog readiness; permission-unverified data is still local only.
// DI enables this exclusively from IHostEnvironment.IsDevelopment(), never a public setting.
public sealed record CatalogVisibilityPolicy(bool AllowDevelopmentSource = false)
{
    public string CacheScope => AllowDevelopmentSource ? "development" : "public";
}
