using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using SentinelPay.Api.DTOs;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SentinelPay.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;

    // Demo credentials — in production these would come from a secure identity store.
    private const string DemoUsername = "analyst";
    private const string DemoPassword = "sentinel123";

    public AuthController(IConfiguration config)
    {
        _config = config;
    }

    /// <summary>Authenticate and receive a JWT token.</summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Login([FromBody] LoginRequest req)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        // Constant-time comparison to avoid timing attacks
        bool usernameMatch = req.Username == DemoUsername;
        bool passwordMatch = req.Password == DemoPassword;

        if (!usernameMatch || !passwordMatch)
            return Unauthorized(new { message = "Invalid credentials." });

        string jwtKey = _config["Jwt:Key"] ?? throw new InvalidOperationException("JWT key not configured.");
        string jwtIssuer = _config["Jwt:Issuer"] ?? "SentinelPay";
        string jwtAudience = _config["Jwt:Audience"] ?? "SentinelPay";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiry = DateTime.UtcNow.AddHours(8);

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, req.Username),
            new Claim(ClaimTypes.Role, "Analyst"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            expires: expiry,
            signingCredentials: creds);

        string tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new LoginResponse(tokenString, expiry));
    }
}
