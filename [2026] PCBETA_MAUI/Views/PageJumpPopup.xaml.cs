using CommunityToolkit.Maui.Views;
using PCBetaMAUI.ViewModels;

namespace PCBetaMAUI.Views;

public partial class PageJumpPopup : Popup
{
    public PageJumpPopup(int currentPage, int totalPage, Func<int, Task> confirmPageAsync)
    {
        InitializeComponent();
        BindingContext = new PageJumpPopupViewModel(
            currentPage,
            totalPage,
            confirmPageAsync,
            () => CloseAsync());
    }
}
