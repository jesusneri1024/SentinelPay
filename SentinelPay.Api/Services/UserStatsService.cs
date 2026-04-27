using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Data;
using SentinelPay.Api.Models;

namespace SentinelPay.Api.Services;

public interface IUserStatsService
{
    Task UpdateStatsAsync(string userId, decimal amount, CancellationToken ct = default);
    Task<UserStats?> GetStatsAsync(string userId, CancellationToken ct = default);
    Task<int> GetRecentTransactionCountAsync(string userId, TimeSpan window, CancellationToken ct = default);
}

public class UserStatsService : IUserStatsService
{
    private readonly AppDbContext _db;

    public UserStatsService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Applies Welford's online algorithm to update rolling mean and variance.
    /// </summary>
    public async Task UpdateStatsAsync(string userId, decimal amount, CancellationToken ct = default)
    {
        var stats = await _db.UserStats.FindAsync([userId], ct);
        double x = (double)amount;

        if (stats == null)
        {
            stats = new UserStats
            {
                UserId = userId,
                Mean = x,
                StdDev = 0,
                TransactionCount = 1,
                UpdatedAt = DateTime.UtcNow
            };
            _db.UserStats.Add(stats);
        }
        else
        {
            int n = stats.TransactionCount + 1;
            double delta = x - stats.Mean;
            double newMean = stats.Mean + delta / n;

            // M2 can't be stored, so we approximate using stored stddev
            double m2Old = stats.StdDev * stats.StdDev * (stats.TransactionCount > 1 ? stats.TransactionCount - 1 : 1);
            double delta2 = x - newMean;
            double m2New = m2Old + delta * delta2;

            stats.Mean = newMean;
            stats.StdDev = n > 1 ? Math.Sqrt(m2New / (n - 1)) : 0;
            stats.TransactionCount = n;
            stats.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<UserStats?> GetStatsAsync(string userId, CancellationToken ct = default)
        => await _db.UserStats.FindAsync([userId], ct);

    public async Task<int> GetRecentTransactionCountAsync(string userId, TimeSpan window, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow - window;
        return await _db.Transactions
            .Where(t => t.UserId == userId && t.CreatedAt >= cutoff)
            .CountAsync(ct);
    }
}
