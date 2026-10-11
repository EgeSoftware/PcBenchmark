using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;
using PcBenchmark.Infrastructure.Import;

namespace PcBenchmark.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("PcBenchmark");
        services.AddMemoryCache();
        services.AddSingleton(new StorageEvidenceVisibility(configuration.GetValue<bool>("StorageSpecifications:ReadApprovedEvidence")));
        services.AddSingleton(new HardwareExpansionOptions(configuration.GetValue<bool>("HardwareExpansion:ReadApprovedSchema")));
        services.AddScoped<ICompatibilityFactsProvider, HardwareExpansionFactsProvider>();
        services.AddScoped<HardwareExpansionImportService>();
        services.AddSingleton(sp => new CatalogVisibilityPolicy(sp.GetService<IHostEnvironment>()?.IsDevelopment() == true));
        services.AddDbContext<PcBenchmarkDbContext>(o =>
        {
            if (string.IsNullOrWhiteSpace(connection)) o.UseSqlServer();
            else o.UseSqlServer(connection, sql => sql.CommandTimeout(10));
        });
        if (string.IsNullOrWhiteSpace(connection)) services.AddScoped<IHardwareCatalog, EmptyHardwareCatalog>();
        else services.AddScoped<IHardwareCatalog, HardwareCatalog>();
        services.AddScoped<IBenchmarkImportService, BenchmarkImportService>();
        services.AddScoped<IHardwareCsvImportService, HardwareCsvImportService>();
        services.AddScoped<ICompatibilityService, VerifiedCompatibilityService>();
        services.AddScoped<IPcBuildService, PcBuildService>();
        return services;
    }
}
