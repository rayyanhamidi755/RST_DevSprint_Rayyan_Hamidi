using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public sealed class AttemptFinalizerService(IServiceScopeFactory scopeFactory, ILogger<AttemptFinalizerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var evaluator = scope.ServiceProvider.GetRequiredService<EvaluationService>();
                var expiredIds = await db.ExamAttempts.AsNoTracking()
                    .Where(x => x.Status == AttemptStatuses.InProgress && x.DeadlineAtUtc <= DateTime.UtcNow)
                    .Select(x => x.Id).Take(100).ToListAsync(stoppingToken);
                foreach (var id in expiredIds)
                {
                    try { await evaluator.FinalizeAsync(id, true); }
                    catch (Exception ex) { logger.LogError(ex, "Could not finalize expired attempt {AttemptId}", id); }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Attempt finalizer cycle failed"); }
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}
