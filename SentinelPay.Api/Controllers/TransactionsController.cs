using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Data;
using SentinelPay.Api.DTOs;
using SentinelPay.Api.Models;
using SentinelPay.Api.Services;
using System.Text.Json;

namespace SentinelPay.Api.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IFraudScorerService _scorer;
    private readonly IUserStatsService _userStats;
    private readonly ILogger<TransactionsController> _logger;

    public TransactionsController(
        AppDbContext db,
        IFraudScorerService scorer,
        IUserStatsService userStats,
        ILogger<TransactionsController> logger)
    {
        _db = db;
        _scorer = scorer;
        _userStats = userStats;
        _logger = logger;
    }

    /// <summary>Ingest a new transaction and return the risk score.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(TransactionWithScoreResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateTransactionRequest req, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var tx = new Transaction
        {
            UserId = req.UserId,
            Amount = req.Amount,
            Currency = req.Currency,
            MerchantCategory = req.MerchantCategory,
            CountryCode = req.CountryCode,
            IpAddress = req.IpAddress,
            CreatedAt = DateTime.UtcNow
        };

        _db.Transactions.Add(tx);
        await _db.SaveChangesAsync(ct);

        // Update rolling stats before scoring so new transaction is reflected
        await _userStats.UpdateStatsAsync(tx.UserId, tx.Amount, ct);

        var stats = await _userStats.GetStatsAsync(tx.UserId, ct);
        int velocity = await _userStats.GetRecentTransactionCountAsync(tx.UserId, TimeSpan.FromMinutes(10), ct);
        var scoreResult = _scorer.Score(tx, stats, velocity);

        _logger.LogInformation(
            "Transaction {Id} ingested for user {UserId}, risk score {Score:F2}",
            tx.Id, tx.UserId, scoreResult.Score);

        var response = new TransactionWithScoreResponse(
            tx.Id, tx.UserId, tx.Amount, tx.Currency, tx.MerchantCategory,
            tx.CountryCode, tx.IpAddress, tx.CreatedAt, tx.IsReviewed,
            scoreResult.Score, scoreResult.Reasons);

        return CreatedAtAction(nameof(GetById), new { id = tx.Id }, response);
    }

    /// <summary>Paginated list of transactions.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TransactionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var query = _db.Transactions.OrderByDescending(t => t.CreatedAt);
        int total = await query.CountAsync(ct);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TransactionResponse(
                t.Id, t.UserId, t.Amount, t.Currency,
                t.MerchantCategory, t.CountryCode, t.IpAddress,
                t.CreatedAt, t.IsReviewed))
            .ToListAsync(ct);

        return Ok(new PagedResult<TransactionResponse>(items, total, page, pageSize));
    }

    /// <summary>Single transaction by ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(TransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var tx = await _db.Transactions.FindAsync([id], ct);
        if (tx == null)
            return NotFound();

        return Ok(new TransactionResponse(
            tx.Id, tx.UserId, tx.Amount, tx.Currency,
            tx.MerchantCategory, tx.CountryCode, tx.IpAddress,
            tx.CreatedAt, tx.IsReviewed));
    }
}
