using SentinelPay.Api.Models;
using SentinelPay.Api.Services;
using Xunit;

namespace SentinelPay.Tests;

public class FraudScorerTests
{
    private readonly FraudScorerService _scorer = new();

    /// <summary>Helper to build a base transaction with sane defaults.</summary>
    private static Transaction BaseTransaction(
        decimal amount = 800m,
        string countryCode = "MX",
        DateTime? createdAt = null) => new()
        {
            Id = Guid.NewGuid(),
            UserId = "user-test",
            Amount = amount,
            Currency = "MXN",
            MerchantCategory = "grocery",
            CountryCode = countryCode,
            IpAddress = "192.168.1.1",
            // Default to a regular business hour (10:00 UTC)
            CreatedAt = createdAt ?? new DateTime(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc)
        };

    private static UserStats NormalStats(double mean = 800, double stdDev = 300, int count = 50) => new()
    {
        UserId = "user-test",
        Mean = mean,
        StdDev = stdDev,
        TransactionCount = count,
        UpdatedAt = DateTime.UtcNow
    };

    // ── Test 1: normal transaction → score < 0.5 ─────────────────────────────
    [Fact]
    public void NormalTransaction_LowZScore_ScoreBelowHalf()
    {
        // amount 800, mean 800, stddev 300 → z = 0
        var tx = BaseTransaction(amount: 800m);
        var stats = NormalStats();

        var result = _scorer.Score(tx, stats, recentTransactionCount: 1);

        Assert.True(result.Score < 0.5, $"Expected score < 0.5 but got {result.Score}");
        Assert.Empty(result.Reasons);
    }

    // ── Test 2: high amount (z > 3) → score >= 0.4 ───────────────────────────
    [Fact]
    public void HighAmount_ZScoreAbove3_ScoreAtLeast0Point4()
    {
        // z = (amount - mean) / stddev = (1800 - 800) / 300 ≈ 3.33
        var tx = BaseTransaction(amount: 1800m);
        var stats = NormalStats(mean: 800, stdDev: 300, count: 50);

        var result = _scorer.Score(tx, stats, recentTransactionCount: 1);

        Assert.True(result.Score >= 0.4, $"Expected score >= 0.4 but got {result.Score}");
        Assert.Contains(result.Reasons, r => r.Contains("z-score") && r.Contains("3"));
    }

    // ── Test 3: unusual country → adds 0.2 ───────────────────────────────────
    [Fact]
    public void UnusualCountry_AddsPointTwo()
    {
        // Use a low-risk amount (z ≈ 0) and daytime hour, only country is flagged
        var tx = BaseTransaction(amount: 800m, countryCode: "RU");
        var stats = NormalStats();

        var result = _scorer.Score(tx, stats, recentTransactionCount: 1);

        Assert.True(result.Score >= 0.2, $"Expected score >= 0.2 but got {result.Score}");
        Assert.Contains(result.Reasons, r => r.Contains("RU"));
    }

    // ── Test 4: night hour → adds 0.1 ────────────────────────────────────────
    [Fact]
    public void NightHour_AddsPointOne()
    {
        var nightTime = new DateTime(2025, 1, 15, 3, 0, 0, DateTimeKind.Utc);
        var tx = BaseTransaction(amount: 800m, createdAt: nightTime);
        var stats = NormalStats();

        var result = _scorer.Score(tx, stats, recentTransactionCount: 1);

        Assert.True(result.Score >= 0.1, $"Expected score >= 0.1 but got {result.Score}");
        Assert.Contains(result.Reasons, r => r.Contains("high-risk hours"));
    }

    // ── Test 5: combined flags → score > 0.7 ─────────────────────────────────
    [Fact]
    public void CombinedFlags_HighScoreAbove0Point7()
    {
        // High amount (z > 3) → +0.4, unusual country → +0.2, night hour → +0.1, velocity → +0.3
        // Total would be 1.0 (clamped), all should exceed 0.7
        var nightTime = new DateTime(2025, 1, 15, 2, 0, 0, DateTimeKind.Utc);
        var tx = BaseTransaction(amount: 5000m, countryCode: "KP", createdAt: nightTime);
        var stats = NormalStats(mean: 800, stdDev: 300, count: 50);

        var result = _scorer.Score(tx, stats, recentTransactionCount: 8);

        Assert.True(result.Score > 0.7, $"Expected score > 0.7 but got {result.Score}");
        Assert.True(result.Reasons.Count >= 3, "Expected at least 3 risk reasons");
    }

    // ── Test 6: amount z-score between 2 and 3 → adds 0.2 ───────────────────
    [Fact]
    public void MediumHighAmount_ZScoreBetween2And3_Adds0Point2()
    {
        // z = (1450 - 800) / 300 ≈ 2.17
        var tx = BaseTransaction(amount: 1450m);
        var stats = NormalStats(mean: 800, stdDev: 300, count: 50);

        var result = _scorer.Score(tx, stats, recentTransactionCount: 1);

        Assert.True(result.Score >= 0.2, $"Expected score >= 0.2 but got {result.Score}");
        Assert.Contains(result.Reasons, r => r.Contains("z-score") && r.Contains("2"));
    }

    // ── Test 7: high velocity → adds 0.3 ─────────────────────────────────────
    [Fact]
    public void HighVelocity_AddsPointThree()
    {
        var tx = BaseTransaction(amount: 800m);
        var stats = NormalStats();

        var result = _scorer.Score(tx, stats, recentTransactionCount: 6);

        Assert.True(result.Score >= 0.3, $"Expected score >= 0.3 but got {result.Score}");
        Assert.Contains(result.Reasons, r => r.Contains("velocity"));
    }

    // ── Test 8: score is always clamped between 0 and 1 ──────────────────────
    [Fact]
    public void Score_IsAlwaysClamped_Between0And1()
    {
        var nightTime = new DateTime(2025, 1, 15, 1, 0, 0, DateTimeKind.Utc);
        var tx = BaseTransaction(amount: 999999m, countryCode: "KP", createdAt: nightTime);
        var stats = NormalStats();

        var result = _scorer.Score(tx, stats, recentTransactionCount: 100);

        Assert.True(result.Score >= 0.0 && result.Score <= 1.0,
            $"Score {result.Score} is outside [0, 1]");
    }

    // ── Test 9: null/insufficient stats → no z-score penalty ─────────────────
    [Fact]
    public void NullStats_NoZScorePenalty()
    {
        var tx = BaseTransaction(amount: 5000m);

        var result = _scorer.Score(tx, stats: null, recentTransactionCount: 1);

        // Without stats there is no z-score component, so no z reasons
        Assert.DoesNotContain(result.Reasons, r => r.Contains("z-score"));
    }
}
