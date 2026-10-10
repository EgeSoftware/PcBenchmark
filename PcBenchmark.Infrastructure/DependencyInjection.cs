using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("PcBenchmark");
        services.AddMemoryCache();
        services.AddDbContext<PcBenchmarkDbContext>(o =>
        {
            if (string.IsNullOrWhiteSpace(connection)) o.UseSqlServer();
            else o.UseSqlServer(connection, sql => sql.CommandTimeout(10));
        });
        if (string.IsNullOrWhiteSpace(connection)) services.AddScoped<IHardwareCatalog, EmptyHardwareCatalog>();
        else services.AddScoped<IHardwareCatalog, HardwareCatalog>();
        services.AddScoped<IBenchmarkImportService, BenchmarkImportService>();
        services.AddScoped<ICompatibilityService, PlannedCompatibilityService>();
        return services;
    }
}
