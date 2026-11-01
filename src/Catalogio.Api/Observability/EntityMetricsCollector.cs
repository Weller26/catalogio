using Catalogio.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Catalogio.Api.Observability;

public sealed class EntityMetricsCollector(IServiceScopeFactory scopeFactory, CatalogioMetrics metrics,
    ILogger<EntityMetricsCollector> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<CatalogioDbContext>();
                var counts = await db.Database.SqlQueryRaw<EntityCounts>(
                    """
                    SELECT (SELECT count(*) FROM items) AS "Items",
                           (SELECT count(*) FROM item_statuses) AS "Statuses",
                           (SELECT count(*) FROM item_types) AS "Types"
                    """).SingleAsync(stoppingToken);
                metrics.SetEntityCounts(counts);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested &&
                (exception is NpgsqlException or TimeoutException || exception.InnerException is NpgsqlException))
            {
                metrics.SetEntityCounts(null);
                logger.LogWarning("Unable to collect catalog counts from PostgreSQL");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public sealed record EntityCounts(long Items, long Statuses, long Types);
