using CommunityToolkit.Mvvm.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PCBetaMAUI.Models;

[Table("UserBlocks")]
public class UserBlock
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    [Required]
    public string BlockedUserId { get; set; } = string.Empty;

    public string BlockedUserName { get; set; } = string.Empty;

    public string From { get; set; } = string.Empty;

    public string Remark { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public DateTime CreateAt { get; set; } = DateTime.Now;
}

public partial class UserBlockItem : ObservableObject
{
    public UserBlockItem(UserBlock entity)
    {
        Entity = entity;
    }

    public UserBlock Entity { get; }
    public int Id => Entity.Id;
    public string BlockedUserId => Entity.BlockedUserId;
    public string BlockedUserName => Entity.BlockedUserName;
    public string From => Entity.From;
    public DateTime CreateAt => Entity.CreateAt;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private bool isEnabled;

    [ObservableProperty]
    private string remark = string.Empty;

}
