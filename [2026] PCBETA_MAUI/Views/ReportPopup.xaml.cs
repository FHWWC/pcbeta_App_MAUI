using CommunityToolkit.Maui.Views;
using PCBetaMAUI.ViewModels;

namespace PCBetaMAUI.Views;

public partial class ReportPopup : Popup
{
    public ReportPopup(
        string userName,
        string userId,
        string postId,
        string floorNumber,
        Func<string, Task> submitAsync)
    {
        InitializeComponent();
        BindingContext = new ReportPopupViewModel(
            userName,
            userId,
            postId,
            floorNumber,
            submitAsync,
            async () => await CloseAsync());
    }
}
