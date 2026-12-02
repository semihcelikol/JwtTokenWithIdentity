namespace JwtTokenWithIdentity.Authentication;

/// <summary>Keeps the refresh token table small by deleting expired rows once a day.</summary>
public sealed partial class ExpiredRefreshTokenCleanupService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ExpiredRefreshTokenCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);

        do
        {
            await DeleteExpiredTokensAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeleteExpiredTokensAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var refreshTokens = scope.ServiceProvider.GetRequiredService<RefreshTokenService>();
            var deleted = await refreshTokens.DeleteExpiredAsync(cancellationToken);
            LogDeleted(deleted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed run must not stop the service; the next tick tries again.
            LogFailed(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} expired refresh tokens.")]
    private partial void LogDeleted(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Deleting expired refresh tokens failed.")]
    private partial void LogFailed(Exception exception);
}
