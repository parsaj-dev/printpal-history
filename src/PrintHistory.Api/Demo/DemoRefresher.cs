namespace PrintHistory.Api.Demo;

/// <summary>
/// Keeps a public demo current without a scheduler: checks when the process starts and every
/// few hours while it stays up. On a host that sleeps when idle, that means the check rides on
/// a visit that has already woken the database, and an idle demo costs nothing.
/// Turned on with Demo:RefreshWhenStale.
/// </summary>
public sealed class DemoRefresher(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DemoRefresher> log)
    : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var written = await scope.ServiceProvider.GetRequiredService<DemoSeeder>().RefreshIfStaleAsync(stoppingToken);
                if (written > 0) log.LogInformation("Demo data rebuilt for today: {Jobs} jobs.", written);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // The demo stays as it was; the next check tries again.
                log.LogWarning(e, "Could not refresh the demo data.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
