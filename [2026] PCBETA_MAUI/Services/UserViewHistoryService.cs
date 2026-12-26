using Microsoft.EntityFrameworkCore;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Services;

public sealed class UserViewHistoryService
{
    private static readonly Lazy<UserViewHistoryService> LazyInstance = new(() => new UserViewHistoryService());
    public static UserViewHistoryService Instance => LazyInstance.Value;

    private UserViewHistoryService()
    {
    }

    public Task InitializeAsync()
    {
        return AppDbContext.EnsureDatabaseCreatedAsync();
    }

    public async Task SaveAsync(
        string threadTitle,
        string threadOwnerName,
        string threadOwnerUserId,
        string threadUri,
        string threadId,
        string threadCategory,
        DateTime threadPostTime)
    {
        var currentUser = UserCredentialsService.Instance;
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || string.IsNullOrWhiteSpace(threadId))
            return;

        await InitializeAsync();
        await using var db = new AppDbContext();
        var history = await db.UserViewHistories.FirstOrDefaultAsync(x =>
            x.UserId == currentUser.UserId && x.ThreadID == threadId);

        if (history == null)
        {
            history = new UserViewHistory
            {
                UserId = currentUser.UserId,
                UserName = currentUser.Username ?? string.Empty,
                ThreadTitle = threadTitle ?? string.Empty,
                ThreadOwnerName = threadOwnerName ?? string.Empty,
                ThreadOwnerUserID = threadOwnerUserId ?? string.Empty,
                ThreadUri = threadUri ?? string.Empty,
                ThreadID = threadId,
                ThreadCategory = threadCategory ?? string.Empty,
                ThreadPostTime = threadPostTime,
                CreateAt = DateTime.Now
            };
            db.UserViewHistories.Add(history);
        }
        else
        {
            history.ThreadTitle = threadTitle ?? string.Empty;
            history.ThreadCategory = threadCategory ?? string.Empty;
            history.CreateAt = DateTime.Now;
        }

        await db.SaveChangesAsync();
    }

    public async Task<List<UserViewHistory>> GetCurrentUserAsync()
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return new List<UserViewHistory>();

        await InitializeAsync();
        await using var db = new AppDbContext();
        return await db.UserViewHistories
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreateAt)
            .ToListAsync();
    }

    public async Task<int> DeleteAsync(IEnumerable<int> ids)
    {
        var userId = UserCredentialsService.Instance.UserId;
        var idList = ids.Distinct().ToList();
        if (string.IsNullOrWhiteSpace(userId) || idList.Count == 0)
            return 0;

        await InitializeAsync();
        await using var db = new AppDbContext();
        var histories = await db.UserViewHistories
            .Where(x => x.UserId == userId && idList.Contains(x.Id))
            .ToListAsync();

        db.UserViewHistories.RemoveRange(histories);
        await db.SaveChangesAsync();
        return histories.Count;
    }
}
