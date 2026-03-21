using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<TwoFactorCode> TwoFactorCodes => Set<TwoFactorCode>();
    public DbSet<PasskeyCredential> PasskeyCredentials => Set<PasskeyCredential>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Users
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Email).HasMaxLength(255).IsRequired();
            entity.Property(u => u.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(u => u.Is2faEnabled).HasDefaultValue(false);
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("NOW()");

            entity.Property(u => u.Role)
                  .HasMaxLength(50)
                  .HasDefaultValue("regular")
                  .IsRequired();

            entity.ToTable(t => t.HasCheckConstraint("CK_Users_Role", "\"Role\" IN ('admin', 'regular')"));

            entity.Property(u => u.IsPasskeyEnabled).HasDefaultValue(false);
        });

        // PasswordResetTokens
        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasIndex(p => p.Token).IsUnique();
            entity.Property(p => p.Token).HasMaxLength(255).IsRequired();

            entity.HasOne(p => p.User)
                  .WithMany(u => u.PasswordResetTokens)
                  .HasForeignKey(p => p.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // TwoFactorCodes
        modelBuilder.Entity<TwoFactorCode>(entity =>
        {
            entity.Property(t => t.Code).HasMaxLength(6).IsRequired();

            entity.HasOne(t => t.User)
                  .WithMany(u => u.TwoFactorCodes)
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Unique composite index to prevent duplicate codes per user (GH-15)
            entity.HasIndex(t => new { t.UserId, t.Code }).IsUnique();
        });

        // PasskeyCredentials
        modelBuilder.Entity<PasskeyCredential>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.HasOne(p => p.User)
                  .WithMany(u => u.PasskeyCredentials)
                  .HasForeignKey(p => p.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.Property(p => p.CredentialId).IsRequired();
            entity.Property(p => p.PublicKey).IsRequired();

            // SignCount maps to bigint to accommodate large replay-counter values safely.
            entity.Property(p => p.SignCount).HasColumnType("bigint");

            entity.HasIndex(p => p.CredentialId).IsUnique();
        });
    }
}
