using Microsoft.EntityFrameworkCore;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Services;

public sealed class AppDbContext : DbContext
{
    private static readonly SemaphoreSlim InitializationLock = new(1, 1);

    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<UserSearchHistory> UserSearchHistories => Set<UserSearchHistory>();
    public DbSet<UserViewHistory> UserViewHistories => Set<UserViewHistory>();

    public static async Task EnsureDatabaseCreatedAsync()
    {
        await InitializationLock.WaitAsync();
        try
        {
            await using var db = new AppDbContext();
            await db.Database.EnsureCreatedAsync();
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS UserViewHistories (
                    Id INTEGER NOT NULL CONSTRAINT PK_UserViewHistories PRIMARY KEY AUTOINCREMENT,
                    UserId TEXT NOT NULL,
                    UserName TEXT NOT NULL DEFAULT '',
                    ThreadTitle TEXT NOT NULL DEFAULT '',
                    ThreadOwnerName TEXT NOT NULL DEFAULT '',
                    ThreadOwnerUserID TEXT NOT NULL DEFAULT '',
                    ThreadUri TEXT NOT NULL DEFAULT '',
                    ThreadID TEXT NOT NULL,
                    ThreadCategory TEXT NOT NULL DEFAULT '',
                    ThreadPostTime TEXT NOT NULL,
                    CreateAt TEXT NOT NULL
                );
                """);
            await db.Database.ExecuteSqlRawAsync("""
                CREATE UNIQUE INDEX IF NOT EXISTS IX_UserViewHistories_UserId_ThreadID
                ON UserViewHistories (UserId, ThreadID);
                """);
        }
        finally
        {
            InitializationLock.Release();
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            var databasePath = Path.Combine(FileSystem.AppDataDirectory, "pcbeta.db3");
            optionsBuilder.UseSqlite($"Data Source={databasePath}");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserBlock>()
            .HasIndex(x => new { x.UserId, x.BlockedUserId })
            .IsUnique();

        modelBuilder.Entity<UserBlock>().Property(x => x.Remark).HasDefaultValue(string.Empty);
        modelBuilder.Entity<UserBlock>().Property(x => x.IsEnabled).HasDefaultValue(true);

        modelBuilder.Entity<UserSearchHistory>()
            .HasIndex(x => new { x.UserId, x.Keyword })
            .IsUnique();

        modelBuilder.Entity<UserSearchHistory>().Property(x => x.Weights).HasDefaultValue(0);
        modelBuilder.Entity<UserSearchHistory>().Property(x => x.Remark).HasDefaultValue(string.Empty);

        modelBuilder.Entity<UserViewHistory>()
            .HasIndex(x => new { x.UserId, x.ThreadID })
            .IsUnique();
    }
}
