using SentinelPay.Api.DTOs;
using SentinelPay.Api.Models;

namespace SentinelPay.Api.Services;

public interface IFraudScorerService
{
    FraudScoreResult Score(Transaction transaction, UserStats? stats, int recentTransactionCount);
}

public class FraudScorerService : IFraudScorerService
{
    private static readonly HashSet<string> AllowedCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        "MX", "US", "CA"
    };

    public FraudScoreResult Score(Transaction transaction, UserStats? stats, int recentTransactionCount)
    {
        double risk = 0.0;
        var reasons = new List<string>();

        // 1. Z-score anomaly detection on amount
        if (stats != null && stats.TransactionCount >= 2 && stats.StdDev > 0)
        {
            double z = (double)(transaction.Amount - (decimal)stats.Mean) / stats.StdDev;
            double absZ = Math.Abs(z);

            if (absZ > 3)
            {
                risk += 0.4;
                reasons.Add($"Amount z-score {z:F2} exceeds threshold of 3 (extreme outlier)");
            }
            else if (absZ > 2)
            {
                risk += 0.2;
                reasons.Add($"Amount z-score {z:F2} exceeds threshold of 2 (moderate outlier)");
            }
        }

        // 2. Velocity check – high frequency in last 10 minutes
        if (recentTransactionCount > 5)
        {
            risk += 0.3;
            reasons.Add($"High transaction velocity: {recentTransactionCount} transactions in last 10 minutes");
        }

        // 3. Unusual country
        if (!string.IsNullOrEmpty(transaction.CountryCode) &&
            !AllowedCountries.Contains(transaction.CountryCode))
        {
            risk += 0.2;
            reasons.Add($"Transaction originated from flagged country: {transaction.CountryCode}");
        }

        // 4. Night-time flag (00:00 – 05:59 UTC)
        int hour = transaction.CreatedAt.ToUniversalTime().Hour;
        if (hour >= 0 && hour <= 5)
        {
            risk += 0.1;
            reasons.Add($"Transaction occurred during high-risk hours (UTC {hour:D2}:00)");
        }

        // Clamp to [0, 1]
        risk = Math.Min(risk, 1.0);

        return new FraudScoreResult(risk, reasons);
    }
}
