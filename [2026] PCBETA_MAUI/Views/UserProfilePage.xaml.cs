using PCBetaMAUI.ViewModels;
using System.Diagnostics;

namespace PCBetaMAUI.Views;

public partial class UserProfilePage : ContentPage, IQueryAttributable
{
    private string _userId = string.Empty;
    private string _loadedUserId = string.Empty;

    public UserProfilePage()
    {
        InitializeComponent();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        try
        {
            _userId = query.TryGetValue("userid", out var value)
                ? Uri.UnescapeDataString(value?.ToString() ?? string.Empty).Trim()
                : string.Empty;

            Debug.WriteLine($"UserProfilePage received userid: {_userId}");
        }
        catch (Exception ex)
        {
            _userId = string.Empty;
            Debug.WriteLine($"UserProfilePage ApplyQueryAttributes error: {ex.Message}");
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            if (!long.TryParse(_userId, out var userId) || userId <= 0)
            {
                await DisplayAlert("提示", "缺少有效的用户 ID，无法打开用户资料。", "确定");
                await Shell.Current.GoToAsync("..");
                return;
            }

            if (_loadedUserId == _userId)
                return;

            if (BindingContext is UserProfileViewModel viewModel)
            {
                _loadedUserId = _userId;
                await viewModel.LoadProfileAsync(_userId);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"UserProfilePage OnAppearing error: {ex.Message}");
        }
    }
}
