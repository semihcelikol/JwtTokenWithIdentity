using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JwtTokenWithIdentity.Tests.Infrastructure;

/// <summary>
/// Runs the real application in memory against an in-memory SQLite database.
/// Each test class gets its own factory, and therefore its own database.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin123!test";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ApiFactory() => _connection.Open();

    public CapturingEmailSender Emails { get; } = new();

    protected virtual void ConfigureSettings(IDictionary<string, string?> settings)
    {
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        CreateSchema();

        var settings = new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789abcdef",
            ["Seed:Admin:Email"] = AdminEmail,
            ["Seed:Admin:Password"] = AdminPassword,
            ["RateLimiting:Authentication:PermitLimit"] = "10000",
            ["Logging:LogLevel:Default"] = "Warning",
        };
        ConfigureSettings(settings);

        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(settings));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.ConfigureDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            services.AddSingleton<IAccountEmailSender>(Emails);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }

    /// <summary>Migrations target SQL Server, so the SQLite schema is created from the model instead.</summary>
    private void CreateSchema()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
    }
}
