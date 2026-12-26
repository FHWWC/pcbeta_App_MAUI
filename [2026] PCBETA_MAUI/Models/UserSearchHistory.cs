namespace PCBetaMAUI.Models;

public sealed class UserSearchHistory
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    public string Keyword { get; set; } = string.Empty;

    public int Weights { get; set; }

    public string Remark { get; set; } = string.Empty;

    public DateTime CreateAt { get; set; }
}
