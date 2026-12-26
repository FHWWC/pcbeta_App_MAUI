using PCBetaMAUI.ViewModels;
namespace PCBetaMAUI.Views;

public partial class UserPostPage : ContentPage, IQueryAttributable
{
    private UserPostViewModel _vm => BindingContext as UserPostViewModel;
    private string _userId = string.Empty;
    private string _userName = string.Empty;
    private string _loadedUserId = string.Empty;

    public UserPostPage()
    {
        InitializeComponent();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _userId = query.TryGetValue("uid", out var value)
            ? Uri.UnescapeDataString(value?.ToString() ?? string.Empty).Trim()
            : string.Empty;
        _userName = query.TryGetValue("username", out var userName)
            ? Uri.UnescapeDataString(userName?.ToString() ?? string.Empty).Trim()
            : string.Empty;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!long.TryParse(_userId, out var userId) || userId <= 0)
        {
            await DisplayAlert("提示", "缺少有效的用户 ID，无法打开用户发布内容。", "确定");
            await Shell.Current.GoToAsync("..");
            return;
        }

        if (_vm != null && _loadedUserId != _userId)
        {
            _loadedUserId = _userId;
            await _vm.InitializeAsync(_userId, _userName);
        }
    }
}
