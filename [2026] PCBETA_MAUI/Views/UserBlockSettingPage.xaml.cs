using PCBetaMAUI.ViewModels;

namespace PCBetaMAUI.Views;

public partial class UserBlockSettingPage : ContentPage
{
    public UserBlockSettingPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is UserBlockSettingViewModel viewModel)
            await viewModel.LoadAsync();
    }
}
