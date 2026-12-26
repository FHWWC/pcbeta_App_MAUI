using PCBetaMAUI.ViewModels;

namespace PCBetaMAUI.Views;

public partial class UserViewHistoryPage : ContentPage
{
    public UserViewHistoryPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is UserViewHistoryViewModel viewModel)
            await viewModel.LoadAsync();
    }

    private void SearchEntry_HandlerChanged(object? sender, EventArgs e)
    {
        if (sender is not Entry entry || entry.Handler?.PlatformView is null)
            return;

#if ANDROID
        if (entry.Handler.PlatformView is Android.Widget.EditText editText)
        {
            editText.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
        }
#elif IOS || MACCATALYST
        if (entry.Handler.PlatformView is UIKit.UITextField textField)
            textField.BorderStyle = UIKit.UITextBorderStyle.None;
#elif WINDOWS
        if (entry.Handler.PlatformView is Microsoft.UI.Xaml.Controls.TextBox textBox)
            textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
    }
}
