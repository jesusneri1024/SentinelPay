using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Data;
using SentinelPay.Api.Models;
using SentinelPay.Api.Services;
using System.Text.Json;

namespace SentinelPay.Api.BackgroundServices;

public class TransactionMonitor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LookbackWindow = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan VelocityWindow = TimeSpan.FromMinutes(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TransactionMonitor> _logger;

    public TransactionMonitor(IServiceScopeFactory scopeFactory, ILogger<TransactionMonitor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("TransactionMonitor started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error in TransactionMonitor cycle");
            }

            await Task.Delay(Interval, stoppingToken);
        }

        _logger.LogInformation("TransactionMonitor stopped");
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var scorer = scope.ServiceProvider.GetRequiredService<IFraudScorerService>();
        var userStatsService = scope.ServiceProvider.GetRequiredService<IUserStatsService>();

        var cutoff = DateTime.UtcNow - LookbackWindow;
        var transactions = await db.Transactions
            .Where(t => !t.IsReviewed && t.CreatedAt >= cutoff)
            .ToListAsync(ct);

        if (transactions.Count == 0)
        {
            _logger.LogDebug("TransactionMonitor: no unreviewed transactions in last {Window}", LookbackWindow);
            return;
        }

        int alertsCreated = 0;

        foreach (var tx in transactions)
        {
            var stats = await userStatsService.GetStatsAsync(tx.UserId, ct);
            int velocity = await userStatsService.GetRecentTransactionCountAsync(tx.UserId, VelocityWindow, ct);

            var result = scorer.Score(tx, stats, velocity);

            if (result.Score > 0.5)
            {
                bool alreadyAlerted = await db.Alerts
                    .AnyAsync(a => a.TransactionId == tx.Id, ct);

                if (!alreadyAlerted)
                {
                    var alert = new Alert
                    {
                        TransactionId = tx.Id,
                        RiskScore = result.Score,
                        Reasons = JsonSerializer.Serialize(result.Reasons),
                        Status = AlertStatus.Open,
                        CreatedAt = DateTime.UtcNow
                    };
                    db.Alerts.Add(alert);
                    alertsCreated++;
                }
            }

            tx.IsReviewed = true;
        }

        await db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "TransactionMonitor cycle complete: {Processed} processed, {Alerts} alerts created",
            transactions.Count, alertsCreated);
    }
}
