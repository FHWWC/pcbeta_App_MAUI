using Microsoft.EntityFrameworkCore;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Services;

public sealed class UserBlockService
{
    private static readonly Lazy<UserBlockService> LazyInstance = new(() => new UserBlockService());
    public static UserBlockService Instance => LazyInstance.Value;

    private UserBlockService()
    {
    }

    public async Task InitializeAsync()
    {
        await AppDbContext.EnsureDatabaseCreatedAsync();
    }

    public async Task<List<UserBlock>> GetCurrentUserBlocksAsync()
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return new List<UserBlock>();

        await InitializeAsync();
        await using var db = new AppDbContext();
        return await db.UserBlocks.AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreateAt)
            .ToListAsync();
    }

    public async Task<HashSet<string>> GetEnabledBlockedUserIdsAsync()
    {
        var userId = UserCredentialsService.Instance.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return new HashSet<string>(StringComparer.Ordinal);

        await InitializeAsync();
        await using var db = new AppDbContext();
        var ids = await db.UserBlocks.AsNoTracking()
            .Where(x => x.UserId == userId && x.IsEnabled)
            .Select(x => x.BlockedUserId)
            .ToListAsync();
        return ids.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<(bool Success, string Error, UserBlock? Block)> AddAsync(
        string blockedUserId, string blockedUserName, string source, string remark = "")
    {
        var currentUser = UserCredentialsService.Instance;
        if (string.IsNullOrWhiteSpace(currentUser.UserId))
            return (false, "当前登录用户UID不可用，请重新登录后再试。", null);
        if (string.IsNullOrWhiteSpace(blockedUserId))
            return (false, "被屏蔽用户UID不可用。", null);
        if (string.Equals(currentUser.UserId, blockedUserId, StringComparison.Ordinal))
            return (false, "不能屏蔽自己。", null);

        await InitializeAsync();
        await using var db = new AppDbContext();
        var exists = await db.UserBlocks.AnyAsync(x =>
            x.UserId == currentUser.UserId && x.BlockedUserId == blockedUserId);
        if (exists)
            return (false, "该用户已经存在于屏蔽列表中。", null);

        var entity = new UserBlock
        {
            UserId = currentUser.UserId,
            UserName = currentUser.Username ?? string.Empty,
            BlockedUserId = blockedUserId,
            BlockedUserName = blockedUserName ?? string.Empty,
            From = source ?? string.Empty,
            Remark = remark ?? string.Empty,
            IsEnabled = true,
            CreateAt = DateTime.Now
        };
        db.UserBlocks.Add(entity);
        try
        {
            await db.SaveChangesAsync();
            return (true, string.Empty, entity);
        }
        catch (DbUpdateException)
        {
            return (false, "该用户已经存在于屏蔽列表中。", null);
        }
    }

    public async Task<bool> UpdateAsync(UserBlock block)
    {
        await InitializeAsync();
        await using var db = new AppDbContext();
        var entity = await db.UserBlocks.FirstOrDefaultAsync(x =>
            x.Id == block.Id && x.UserId == UserCredentialsService.Instance.UserId);
        if (entity == null)
            return false;
        entity.Remark = block.Remark ?? string.Empty;
        entity.IsEnabled = block.IsEnabled;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<int> DeleteAsync(IEnumerable<int> ids)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return 0;
        await InitializeAsync();
        await using var db = new AppDbContext();
        var entities = await db.UserBlocks.Where(x =>
            idList.Contains(x.Id) && x.UserId == UserCredentialsService.Instance.UserId).ToListAsync();
        db.UserBlocks.RemoveRange(entities);
        await db.SaveChangesAsync();
        return entities.Count;
    }
}
