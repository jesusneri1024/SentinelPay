using Microsoft.EntityFrameworkCore;
using SentinelPay.Api.Models;

namespace SentinelPay.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<UserStats> UserStats => Set<UserStats>();
    public DbSet<Alert> Alerts => Set<Alert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Amount).HasPrecision(18, 4);
            entity.HasIndex(t => t.UserId);
            entity.HasIndex(t => t.CreatedAt);
        });

        modelBuilder.Entity<UserStats>(entity =>
        {
            entity.HasKey(u => u.UserId);
        });

        modelBuilder.Entity<Alert>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasOne(a => a.Transaction)
                  .WithMany()
                  .HasForeignKey(a => a.TransactionId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(a => a.Status).HasConversion<string>();
        });
    }
}
