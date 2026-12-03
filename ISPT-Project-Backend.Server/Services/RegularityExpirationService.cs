using BD;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;

namespace ISPT_Project_Backend.Server.Services;

public sealed class RegularityExpirationService(
    IServiceScopeFactory scopeFactory,
    ILogger<RegularityExpirationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await MarkExpiredRegularities(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudieron actualizar los cursados con regularidad vencida.");
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }

            var nextRun = DateTime.Today.AddDays(1);
            var delay = nextRun - DateTime.Now;
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, stoppingToken);
        }
    }

    private async Task MarkExpiredRegularities(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = DateTime.Today;
        var updatedCount = await context.FileDivisions
            .Where(fileDivision => fileDivision.state
                && fileDivision.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Aceptado
                && fileDivision.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Regular
                && fileDivision.StudentSubjectDateExpiration.HasValue
                && fileDivision.StudentSubjectDateExpiration.Value < today)
            .ExecuteUpdateAsync(update => update
                .SetProperty(fileDivision => fileDivision.StudentFileSubjectStatus, EnumStudentFileSubjectStatus.Libre)
                .SetProperty(fileDivision => fileDivision.UpdatedAt, DateTime.UtcNow)
                .SetProperty(fileDivision => fileDivision.UpdatedBy, AuditActorDefaults.SystemActorId),
                cancellationToken);

        if (updatedCount == 0)
            return;

        logger.LogInformation("{Count} cursados pasaron a Libre por vencimiento de regularidad.", updatedCount);
    }
}
