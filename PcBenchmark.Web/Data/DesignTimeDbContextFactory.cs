using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Web.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PcBenchmarkDbContext>
{
    public PcBenchmarkDbContext CreateDbContext(string[] args)
    {
        var root = Directory.Exists("PcBenchmark.Web") ? Path.GetFullPath("PcBenchmark.Web") : Directory.GetCurrentDirectory();
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Development";
        var configuration = new ConfigurationBuilder().SetBasePath(root)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true);
        if (environment == "Development") configuration.AddUserSecrets<Program>(optional: true);
        var connection = configuration.AddEnvironmentVariables().Build().GetConnectionString("PcBenchmark");
        var options = new DbContextOptionsBuilder<PcBenchmarkDbContext>();
        if (string.IsNullOrWhiteSpace(connection)) options.UseSqlServer();
        else options.UseSqlServer(connection);
        return new(options.Options);
    }
}
