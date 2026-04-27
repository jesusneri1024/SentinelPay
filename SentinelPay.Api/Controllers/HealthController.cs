using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Data;

namespace SentinelPay.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _db;

    public HealthController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Returns service health status.</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        bool dbReachable;
        try
        {
            dbReachable = await _db.Database.CanConnectAsync(ct);
        }
        catch
        {
            dbReachable = false;
        }

        var status = new
        {
            status = dbReachable ? "healthy" : "degraded",
            database = dbReachable ? "connected" : "unreachable",
            timestamp = DateTime.UtcNow
        };

        return dbReachable ? Ok(status) : StatusCode(StatusCodes.Status503ServiceUnavailable, status);
    }
}
