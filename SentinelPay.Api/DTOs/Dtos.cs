using System.ComponentModel.DataAnnotations;

namespace SentinelPay.Api.DTOs;

public record CreateTransactionRequest(
    [Required] string UserId,
    [Required][Range(0.01, double.MaxValue)] decimal Amount,
    string Currency = "MXN",
    string MerchantCategory = "",
    [Required] string CountryCode = "MX",
    string IpAddress = ""
);

public record TransactionResponse(
    Guid Id,
    string UserId,
    decimal Amount,
    string Currency,
    string MerchantCategory,
    string CountryCode,
    string IpAddress,
    DateTime CreatedAt,
    bool IsReviewed
);

public record TransactionWithScoreResponse(
    Guid Id,
    string UserId,
    decimal Amount,
    string Currency,
    string MerchantCategory,
    string CountryCode,
    string IpAddress,
    DateTime CreatedAt,
    bool IsReviewed,
    double RiskScore,
    List<string> RiskReasons
);

public record PagedResult<T>(
    List<T> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public record AlertResponse(
    Guid Id,
    Guid TransactionId,
    double RiskScore,
    List<string> Reasons,
    string Status,
    DateTime CreatedAt
);

public record LoginRequest(
    [Required] string Username,
    [Required] string Password
);

public record LoginResponse(string Token, DateTime ExpiresAt);

public record FraudScoreResult(double Score, List<string> Reasons);
