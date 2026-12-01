using BD;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;

namespace ISPT_Project_Backend.Server.Services;

public sealed class InscriptionRequestClosureService(
    IServiceScopeFactory scopeFactory,
    ILogger<InscriptionRequestClosureService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        do
        {
            try
            {
                await RejectExpiredRequests(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudieron rechazar las solicitudes de inscripción vencidas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RejectExpiredRequests(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = DateTime.Today;
        var expiredSchoolYearIds = await context.SchoolYears.AsNoTracking()
            .Where(schoolYear => schoolYear.state && schoolYear.EndDate.Date < today)
            .Select(schoolYear => schoolYear.Id)
            .ToListAsync(cancellationToken);

        if (expiredSchoolYearIds.Count == 0)
            return;

        var pendingRequests = await context.FileDivisions
            .Where(request => request.state
                && expiredSchoolYearIds.Contains(request.Division!.SchoolYearId)
                && request.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Pendiente)
            .ToListAsync(cancellationToken);

        if (pendingRequests.Count == 0)
            return;

        foreach (var request in pendingRequests)
            request.FileDivisionAdmitedStatus = EnumFileDivisionAdmitedStatus.Rechazado;

        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Se rechazaron automáticamente {Count} solicitudes de inscripción vencidas.", pendingRequests.Count);
    }
}
