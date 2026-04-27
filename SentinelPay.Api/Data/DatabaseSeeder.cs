using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Models;

namespace SentinelPay.Api.Data;

public static class DatabaseSeeder
{
    private static readonly Random Rng = new(42);

    private static readonly string[] UserIds = ["user-001", "user-002", "user-003", "user-004", "user-005"];
    private static readonly string[] Categories = ["grocery", "restaurant", "fuel", "pharmacy", "electronics", "clothing"];
    private static readonly string[] NormalCountries = ["MX", "US", "CA"];
    private static readonly string[] FraudCountries = ["RU", "KP", "NG", "IR"];

    public static async Task SeedAsync(AppDbContext db)
    {
        // Only seed if tables are empty
        if (await db.Transactions.AnyAsync())
            return;

        var now = DateTime.UtcNow;
        var transactions = new List<Transaction>();
        var userStatsMap = new Dictionary<string, (double Mean, double M2, int Count)>();

        // ── 200 normal transactions spread over 30 days ───────────────────────
        for (int i = 0; i < 200; i++)
        {
            var userId = UserIds[Rng.Next(UserIds.Length)];
            decimal amount = (decimal)(Rng.NextGaussian(800, 300));
            if (amount < 10) amount = 10;

            var tx = new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Amount = Math.Round(amount, 2),
                Currency = "MXN",
                MerchantCategory = Categories[Rng.Next(Categories.Length)],
                CountryCode = NormalCountries[Rng.Next(NormalCountries.Length)],
                IpAddress = $"192.168.{Rng.Next(1, 255)}.{Rng.Next(1, 255)}",
                CreatedAt = now.AddDays(-Rng.Next(0, 30)).AddHours(Rng.Next(6, 23)),
                IsReviewed = true
            };

            transactions.Add(tx);
            UpdateWelford(userStatsMap, userId, (double)tx.Amount);
        }

        // ── 10 clearly fraudulent transactions ────────────────────────────────
        for (int i = 0; i < 10; i++)
        {
            var userId = UserIds[Rng.Next(UserIds.Length)];
            // High amount (mean=800, stddev≈300 → z > 3 requires amount > 800 + 3*300 = 1700)
            decimal amount = (decimal)(Rng.Next(5000, 15000));

            var tx = new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Amount = amount,
                Currency = "MXN",
                MerchantCategory = "electronics",
                CountryCode = FraudCountries[Rng.Next(FraudCountries.Length)],
                IpAddress = $"10.{Rng.Next(1, 255)}.{Rng.Next(1, 255)}.{Rng.Next(1, 255)}",
                // Night hour UTC 00–05
                CreatedAt = now.AddDays(-Rng.Next(0, 3)).Date.AddHours(Rng.Next(0, 5)),
                IsReviewed = false
            };

            transactions.Add(tx);
            UpdateWelford(userStatsMap, userId, (double)tx.Amount);
        }

        await db.Transactions.AddRangeAsync(transactions);

        // ── UserStats ─────────────────────────────────────────────────────────
        var statsEntities = userStatsMap.Select(kvp =>
        {
            double stddev = kvp.Value.Count > 1
                ? Math.Sqrt(kvp.Value.M2 / (kvp.Value.Count - 1))
                : 300;

            return new UserStats
            {
                UserId = kvp.Key,
                Mean = kvp.Value.Mean,
                StdDev = stddev,
                TransactionCount = kvp.Value.Count,
                UpdatedAt = DateTime.UtcNow
            };
        }).ToList();

        await db.UserStats.AddRangeAsync(statsEntities);
        await db.SaveChangesAsync();
    }

    private static void UpdateWelford(Dictionary<string, (double Mean, double M2, int Count)> map, string userId, double x)
    {
        if (!map.TryGetValue(userId, out var s))
            s = (0, 0, 0);

        int n = s.Count + 1;
        double delta = x - s.Mean;
        double newMean = s.Mean + delta / n;
        double delta2 = x - newMean;
        double newM2 = s.M2 + delta * delta2;

        map[userId] = (newMean, newM2, n);
    }
}

internal static class RandomExtensions
{
    /// <summary>Box-Muller transform to generate a normally distributed value.</summary>
    public static double NextGaussian(this Random rng, double mean, double stddev)
    {
        double u1 = 1.0 - rng.NextDouble();
        double u2 = 1.0 - rng.NextDouble();
        double randStdNormal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        return mean + stddev * randStdNormal;
    }
}
