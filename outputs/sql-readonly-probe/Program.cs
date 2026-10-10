using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure;
using PcBenchmark.Infrastructure.Data;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var secretConfig = new ConfigurationBuilder().AddUserSecrets("PcBenchmark-Web-Development").Build();
var config = new ConfigurationBuilder()
    .SetBasePath(Path.Combine(root, "PcBenchmark.Web"))
    .AddJsonFile("appsettings.json")
    .AddJsonFile("appsettings.Development.json")
    .AddUserSecrets("PcBenchmark-Web-Development")
    .AddEnvironmentVariables().Build();
var connectionString = config.GetConnectionString("PcBenchmark") ?? throw new InvalidOperationException("Connection missing");
var settings = new SqlConnectionStringBuilder(connectionString);
if (settings.DataSource != "localhost" || settings.InitialCatalog != "PcBenchmark")
    throw new InvalidOperationException("Target differs from authorized localhost/PcBenchmark");
Print("Configuration", new {
    settings.DataSource, settings.InitialCatalog, Encrypt = settings.Encrypt.ToString(),
    settings.TrustServerCertificate, settings.IntegratedSecurity, settings.ConnectTimeout,
    SameAsUserSecrets = connectionString == secretConfig.GetConnectionString("PcBenchmark"),
    SqlClientAssembly = typeof(SqlConnection).Assembly.GetName().Version?.ToString(),
    SqlClientProduct = FileVersionInfo.GetVersionInfo(typeof(SqlConnection).Assembly.Location).ProductVersion,
    EFCore = typeof(DbContext).Assembly.GetName().Version?.ToString(), Runtime = Environment.Version.ToString()
});
await using (var sql = new SqlConnection(connectionString))
{
    var opened = false;
    await Test("SqlClient.Open", async () => { await sql.OpenAsync(); opened = true; return new { sql.ServerVersion, sql.Database }; });
    if (opened)
    {
        await Query(sql, "Hardware.Count", "SELECT COUNT(*) AS [Count] FROM [dbo].[Hardware]");
        await Query(sql, "Brands.Count", "SELECT COUNT(*) AS [Count] FROM [dbo].[Brands]");
        await Query(sql, "InitialCreate", "SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261009234940_InitialCreate'");
        await Query(sql, "ServerIdentity", "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS ProductVersion, CAST(SERVERPROPERTY('ProductLevel') AS nvarchar(128)) AS ProductLevel, CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS Edition, CAST(SERVERPROPERTY('IsIntegratedSecurityOnly') AS int) AS WindowsAuthenticationOnly, DB_NAME() AS DatabaseName");
        await Query(sql, "SessionSecurity", "SELECT net_transport, encrypt_option, auth_scheme FROM sys.dm_exec_connections WHERE session_id = @@SPID");
    }
    else Print("SqlQueries", new { Status = "NotExecuted", Reason = "Connection could not open" });
}
var audit = new ReadOnlyAudit();
var services = new ServiceCollection();
services.AddLogging();
services.AddInfrastructure(config);
services.AddDbContext<PcBenchmarkDbContext>(o => o.AddInterceptors(audit));
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
Print("CatalogRegistration", new { Type = catalog.GetType().FullName, Provider = db.Database.ProviderName, Cache = "Fresh instance" });
foreach (var kind in Enum.GetValues<HardwareKind>())
{
    await Test($"HardwareCatalog.Search.{kind}", async () => {
        var before = audit.Completed;
        var page = await catalog.SearchAsync(kind, null, CancellationToken.None);
        return new { Availability = page.Availability.ToString(), Count = page.Items.Count,
            SqlCommandsCompleted = audit.Completed - before,
            MatchesDirectEFRead = page.Availability == CatalogAvailability.Available
                ? (bool?)page.Items.Select(x => x.Id).SequenceEqual(await db.Hardware.AsNoTracking()
                    .Where(h => h.IsPublished && h.Kind == kind).OrderBy(h => h.Brand.Name).ThenBy(h => h.Model)
                    .Take(100).Select(h => h.Id).ToListAsync()) : null };
    });
}
Print("ReadOnlyAudit", new { audit.Attempted, audit.Completed, TrackedEntities = db.ChangeTracker.Entries().Count() });

static void Print(string test, object result) => Console.WriteLine(JsonSerializer.Serialize(new { Test = test, Result = result }));
static async Task Test(string name, Func<Task<object>> action)
{
    try { Print(name, new { Status = "Success", Data = await action() }); }
    catch (Exception ex)
    {
        var chain = new List<object>();
        for (Exception? current = ex; current is not null; current = current.InnerException)
            chain.Add(new { Type = current.GetType().FullName, current.Message, HResult = $"0x{current.HResult:X8}",
                SqlErrors = current is SqlException s ? s.Errors.Cast<SqlError>().Select(e => new { e.Number, e.State, e.Class, e.Message }).ToArray() : null });
        Print(name, new { Status = "Failed", Errors = chain });
    }
}
static async Task Query(SqlConnection connection, string name, string text) => await Test(name, async () =>
{
    await using var command = connection.CreateCommand();
    command.CommandText = text;
    command.CommandTimeout = 10;
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<Dictionary<string, object?>>();
    while (await reader.ReadAsync())
    {
        var row = new Dictionary<string, object?>();
        for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        rows.Add(row);
    }
    return rows;
});

sealed class ReadOnlyAudit : DbCommandInterceptor
{
    public int Attempted { get; private set; }
    public int Completed { get; private set; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (!command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only SELECT is authorized");
        Attempted++;
        return ValueTask.FromResult(result);
    }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        Completed++;
        return ValueTask.FromResult(result);
    }
}
