using CommunityToolkit.Mvvm.ComponentModel;

namespace PCBetaMAUI.Models;

public partial class PostTypeOption : ObservableObject
{
    public string Name { get; }
    public string SpecialId { get; }

    [ObservableProperty]
    private bool isSelected;

    public PostTypeOption(string name, string specialId)
    {
        Name = name;
        SpecialId = specialId;
    }
}
