using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Data;
using SentinelPay.Api.DTOs;
using SentinelPay.Api.Models;
using System.Text.Json;

namespace SentinelPay.Api.Controllers;

[ApiController]
[Route("api/alerts")]
public class AlertsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILogger<AlertsController> _logger;

    public AlertsController(AppDbContext db, ILogger<AlertsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>Paginated alerts, filterable by status.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AlertResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        IQueryable<Alert> query = _db.Alerts.OrderByDescending(a => a.CreatedAt);

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<AlertStatus>(status, ignoreCase: true, out var statusEnum))
        {
            query = query.Where(a => a.Status == statusEnum);
        }

        int total = await query.CountAsync(ct);

        var rawItems = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = rawItems.Select(a => new AlertResponse(
                a.Id,
                a.TransactionId,
                a.RiskScore,
                JsonSerializer.Deserialize<List<string>>(a.Reasons) ?? new List<string>(),
                a.Status.ToString(),
                a.CreatedAt))
            .ToList();

        return Ok(new PagedResult<AlertResponse>(items, total, page, pageSize));
    }

    /// <summary>Resolve an alert (requires JWT).</summary>
    [HttpPatch("{id:guid}/resolve")]
    [Authorize]
    [ProducesResponseType(typeof(AlertResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Resolve(Guid id, CancellationToken ct)
    {
        var alert = await _db.Alerts.FindAsync([id], ct);
        if (alert == null)
            return NotFound();

        if (alert.Status == AlertStatus.Resolved)
            return Conflict(new { message = "Alert is already resolved." });

        alert.Status = AlertStatus.Resolved;
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Alert {AlertId} resolved by {User}", id, User.Identity?.Name);

        var response = new AlertResponse(
            alert.Id,
            alert.TransactionId,
            alert.RiskScore,
            JsonSerializer.Deserialize<List<string>>(alert.Reasons) ?? new List<string>(),
            alert.Status.ToString(),
            alert.CreatedAt);

        return Ok(response);
    }
}
