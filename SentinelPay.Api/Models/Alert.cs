namespace SentinelPay.Api.Models;

public enum AlertStatus
{
    Open,
    Resolved,
    Escalated
}

public class Alert
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid TransactionId { get; set; }

    public Transaction Transaction { get; set; } = null!;

    public double RiskScore { get; set; }

    /// <summary>JSON-serialized array of reason strings.</summary>
    public string Reasons { get; set; } = "[]";

    public AlertStatus Status { get; set; } = AlertStatus.Open;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
