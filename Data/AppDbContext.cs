namespace StudyTracker.API.Models;
using Microsoft.EntityFrameworkCore;
using StudyTracker.API.Models;

public class AppDbContext : DbContext
    {
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {  }

    public DbSet<Study> Studies { get; set; } = null!;

    public DbSet<Category> Categories { get; set; } = null!;

    public DbSet<StudySession> StudySessions { get; set; }

    public DbSet<User> Users { get; set; }

    public DbSet<RefreshToken> RefreshTokens { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Study>()
            .Property(s => s.IsArchived)
            .HasDefaultValue(false);

        modelBuilder.Entity<Study>()
            .HasOne(s => s.Category)
            .WithMany()
            .HasForeignKey(s => s.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Study>()
            .HasOne(s => s.User)
            .WithMany(u => u.Studies)
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<Category>()
            .HasOne(c => c.User)
            .WithMany(u => u.Categories)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<StudySession>()
            .HasOne(ss => ss.User)
            .WithMany(u => u.StudySessions)
            .HasForeignKey(ss => ss.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<RefreshToken>()
            .HasOne(rt => rt.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RefreshToken>()
            .Property(rt => rt.Token)
            .IsRequired()
            .HasMaxLength(500);

        modelBuilder.Entity<RefreshToken>()
            .HasIndex(rt => rt.Token)
            .IsUnique();


        modelBuilder.Entity<User>()
            .HasIndex(u => u.NormalizedEmail)
            .IsUnique();
    }

}

