using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Email;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JwtTokenWithIdentity.Infrastructure;

public static class ServiceCollectionExtensions
{
    private const string ConnectionStringName = "DefaultConnection";
    private const string CorsOriginsKey = "Cors:AllowedOrigins";
    private const string DataProtectionKeysKey = "DataProtection:KeysDirectory";
    private const string ApplicationName = "JwtTokenWithIdentity";

    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
        services.AddOptions<AdminAccountOptions>().BindConfiguration(AdminAccountOptions.SectionName);
        services.AddScoped<DatabaseInitializer>();

        // Pooling reuses context instances; the connection string is read once, when the pool is built.
        return services.AddDbContextPool<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException($"ConnectionStrings:{ConnectionStringName} is not configured.");
            }

            options.UseSqlServer(connectionString);
        });
    }

    public static IServiceCollection AddIdentityServices(this IServiceCollection services, IConfiguration configuration)
    {
        // AddIdentityCore instead of AddIdentity: no cookie handlers, the API is token-only.
        services.AddIdentityCore<ApplicationUser>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.SignIn.RequireConfirmedEmail = true;
                    options.Password.RequiredLength = 8;
                    options.Lockout.AllowedForNewUsers = true;
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddSignInManager()
                .AddDefaultTokenProviders();

        // Email confirmation and password reset codes are protected with these keys. Persist them
        // when running in containers or on several instances, otherwise codes break after a restart.
        var dataProtection = services.AddDataProtection().SetApplicationName(ApplicationName);
        var keysDirectory = configuration[DataProtectionKeysKey];
        if (!string.IsNullOrWhiteSpace(keysDirectory))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
        }

        services.AddScoped<LoginService>();
        return services;
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
                .BindConfiguration(JwtOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SigningKeyProvider>();
        services.AddSingleton<AccessTokenFactory>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<AuthTokenIssuer>();
        services.AddHostedService<ExpiredRefreshTokenCleanupService>();

        services.ConfigureOptions<ConfigureJwtBearerOptions>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddAuthorizationBuilder()
                .AddPolicy(Policies.ManageProducts, policy => policy.RequireRole(Roles.Admin, Roles.Manager));

        return services;
    }

    /// <summary>Only explicitly listed origins may call the API from a browser.</summary>
    public static IServiceCollection AddConfiguredCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection(CorsOriginsKey).Get<string[]>() ?? [];

        return services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));
    }

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecurityTransformer>();
            options.AddOperationTransformer<BearerSecurityTransformer>();
        });

    /// <summary>
    /// The development sender writes codes to the log. Other environments must register a real
    /// <see cref="IAccountEmailSender"/>; the app refuses to start without one.
    /// </summary>
    public static IServiceCollection AddAccountEmailSender(this IServiceCollection services, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            services.AddSingleton<IAccountEmailSender, LoggingAccountEmailSender>();
        }

        return services;
    }

    public static void EnsureAccountEmailSenderIsRegistered(this IServiceProvider services)
    {
        if (services.GetService<IAccountEmailSender>() is null)
        {
            throw new InvalidOperationException(
                $"No {nameof(IAccountEmailSender)} is registered. Register an implementation that sends real emails for this environment.");
        }
    }
}
