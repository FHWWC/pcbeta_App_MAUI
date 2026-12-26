using Microsoft.EntityFrameworkCore;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Services;

public sealed class UserSearchHistoryService
{
    private static readonly Lazy<UserSearchHistoryService> LazyInstance = new(() => new UserSearchHistoryService());
    public static UserSearchHistoryService Instance => LazyInstance.Value;

    private UserSearchHistoryService()
    {
    }

    public async Task InitializeAsync()
    {
        await AppDbContext.EnsureDatabaseCreatedAsync();
    }

    public async Task<List<UserSearchHistory>> GetCurrentUserAsync()
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return new List<UserSearchHistory>();

        await InitializeAsync();
        await using var db = new AppDbContext();
        return await db.UserSearchHistories.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.Weights)
            .ThenByDescending(x => x.CreateAt)
            .ToListAsync();
    }

    public async Task SaveAsync(string keyword)
    {
        var currentUser = UserCredentialsService.Instance;
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || string.IsNullOrWhiteSpace(keyword))
            return;

        await InitializeAsync();
        await using var db = new AppDbContext();
        var history = await db.UserSearchHistories.FirstOrDefaultAsync(x =>
            x.UserId == currentUser.UserId && x.Keyword == keyword);

        if (history == null)
        {
            db.UserSearchHistories.Add(new UserSearchHistory
            {
                UserId = currentUser.UserId,
                UserName = currentUser.Username ?? string.Empty,
                Keyword = keyword,
                Weights = 0,
                Remark = string.Empty,
                CreateAt = DateTime.Now
            });
        }
        else
        {
            history.UserName = currentUser.Username ?? string.Empty;
            history.CreateAt = DateTime.Now;
        }

        await db.SaveChangesAsync();
    }

    public async Task ClearCurrentUserAsync()
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return;

        await InitializeAsync();
        await using var db = new AppDbContext();
        var histories = await db.UserSearchHistories
            .Where(x => x.UserId == userId)
            .ToListAsync();
        db.UserSearchHistories.RemoveRange(histories);
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return;

        await InitializeAsync();
        await using var db = new AppDbContext();
        var history = await db.UserSearchHistories.FirstOrDefaultAsync(x =>
            x.Id == id && x.UserId == userId);

        if (history == null)
            return;

        db.UserSearchHistories.Remove(history);
        await db.SaveChangesAsync();
    }
}
