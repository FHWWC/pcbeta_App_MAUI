using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Controls;

namespace PCBetaMAUI.Models;

public partial class NewThreadPollOption : ObservableObject
{
    public string OptionId { get; set; } = string.Empty;
    public string DisplayOrder { get; set; } = "0";

    [ObservableProperty]
    private string text = string.Empty;

    [ObservableProperty]
    private string pollImageAid = string.Empty;

    [ObservableProperty]
    private bool isPollImageReplaced;

    [ObservableProperty]
    private string pollImageUrl = string.Empty;

    [ObservableProperty]
    private ImageSource? pollImageSource;

    [ObservableProperty]
    private bool isUploadingImage;
}
