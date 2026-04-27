using System.ComponentModel.DataAnnotations;

namespace SentinelPay.Api.Models;

public class UserStats
{
    [Key]
    public string UserId { get; set; } = string.Empty;

    public double Mean { get; set; }

    public double StdDev { get; set; }

    public int TransactionCount { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
