using BD;
using Microsoft.EntityFrameworkCore;

namespace ISPT_Project_Backend.Server.Services;

public sealed class NewsExpirationService(
    IServiceScopeFactory scopeFactory,
    ILogger<NewsExpirationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        do
        {
            try
            {
                await ExpireNews(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudieron eliminar las novedades vencidas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireNews(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var expiredCount = await context.News
            .Where(news => news.state && news.ExpiresAt.HasValue && news.ExpiresAt.Value <= now)
            .ExecuteUpdateAsync(update => update
                .SetProperty(news => news.state, false)
                .SetProperty(news => news.UpdatedAt, now)
                .SetProperty(news => news.UpdatedBy, AuditActorDefaults.SystemActorId), cancellationToken);

        if (expiredCount > 0)
            logger.LogInformation("Se eliminaron automáticamente {Count} novedades vencidas.", expiredCount);
    }
}
