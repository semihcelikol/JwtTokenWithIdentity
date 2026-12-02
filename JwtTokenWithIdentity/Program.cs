using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
       .AddPersistence()
       .AddIdentityServices(builder.Configuration)
       .AddJwtAuthentication()
       .AddAuthenticationRateLimiting(builder.Configuration)
       .AddConfiguredCors(builder.Configuration)
       .AddAccountEmailSender(builder.Environment)
       .AddApiDocumentation()
       .AddProblemDetails()
       .AddControllers();

var app = builder.Build();

app.Services.EnsureAccountEmailSenderIsRegistered();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(app.Lifetime.ApplicationStopping);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapJwks();

await app.RunAsync();
