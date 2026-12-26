using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PCBetaMAUI.Models;

[Table("UserViewHistories")]
public class UserViewHistory
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string ThreadTitle { get; set; } = string.Empty;
    public string ThreadOwnerName { get; set; } = string.Empty;
    public string ThreadOwnerUserID { get; set; } = string.Empty;
    public string ThreadUri { get; set; } = string.Empty;
    public string ThreadID { get; set; } = string.Empty;
    public string ThreadCategory { get; set; } = string.Empty;
    public DateTime ThreadPostTime { get; set; }
    public DateTime CreateAt { get; set; }
}

public partial class UserViewHistoryItem : ObservableObject
{
    public UserViewHistoryItem(UserViewHistory entity)
    {
        Entity = entity;
    }

    public UserViewHistory Entity { get; }
    public int Id => Entity.Id;
    public string UserId => Entity.UserId;
    public string UserName => Entity.UserName;
    public string ThreadTitle => Entity.ThreadTitle;
    public string ThreadOwnerName => Entity.ThreadOwnerName;
    public string ThreadOwnerUserID => Entity.ThreadOwnerUserID;
    public string ThreadUri => Entity.ThreadUri;
    public string ThreadID => Entity.ThreadID;
    public string ThreadCategory => Entity.ThreadCategory;
    public DateTime ThreadPostTime => Entity.ThreadPostTime;
    public DateTime CreateAt => Entity.CreateAt;

    [ObservableProperty]
    private bool isSelected;
}
