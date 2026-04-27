using System.ComponentModel.DataAnnotations;

namespace SentinelPay.Api.Models;

public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    public decimal Amount { get; set; }

    public string Currency { get; set; } = "MXN";

    public string MerchantCategory { get; set; } = string.Empty;

    public string CountryCode { get; set; } = string.Empty;

    public string IpAddress { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsReviewed { get; set; } = false;
}
