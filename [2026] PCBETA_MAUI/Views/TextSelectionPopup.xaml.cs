using CommunityToolkit.Maui.Views;
using PCBetaMAUI.ViewModels;

namespace PCBetaMAUI.Views;

public sealed partial class TextSelectionPopup : Popup
{
    public TextSelectionPopup(string text)
    {
        InitializeComponent();
        BindingContext = new TextSelectionPopupViewModel(text, async () => await CloseAsync());
    }
}
