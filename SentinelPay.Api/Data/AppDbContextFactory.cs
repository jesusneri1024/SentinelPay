using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SentinelPay.Api.Data;

/// <summary>
/// Used by EF Core tools (dotnet-ef migrations) at design time
/// so MySQL connectivity is not required to generate migrations.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        // Use a placeholder connection string; real one comes from appsettings at runtime
        optionsBuilder.UseMySql(
            "Server=localhost;Port=8889;Database=sentinelpay;User Id=root;Password=root;",
            new MySqlServerVersion(new Version(8, 0, 33)));

        return new AppDbContext(optionsBuilder.Options);
    }
}
