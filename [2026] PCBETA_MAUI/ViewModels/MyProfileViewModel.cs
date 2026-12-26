using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Diagnostics;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;
using PCBetaMAUI;

namespace PCBetaMAUI.ViewModels;

/// <summary>
/// ViewModel for user profile page
/// </summary>
public partial class MyProfileViewModel : ObservableObject
{
    private readonly ApiService _apiService;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private UserProfileInfo? profileInfo;

    [ObservableProperty]
    private bool isLoading = false;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private bool hasMedals = false;

    public MyProfileViewModel()
    {
        _apiService = new ApiService();
        _navigationService = new NavigationService();
    }

    [RelayCommand]
    public async Task OpenBlockSettingsAsync()
    {
        await _navigationService.NavigateToAsync("userblocksettings");
    }

    [RelayCommand]
    public async Task OpenViewHistoryAsync()
    {
        await _navigationService.NavigateToAsync("userviewhistory");
    }

    [RelayCommand]
    public async Task LogoutAsync()
    {
        try
        {
            var logoutUrl = UserCredentialsService.Instance.LogoutUrl;
            if (!string.IsNullOrEmpty(logoutUrl))
            {
                Debug.WriteLine($"Logging out with URL: {logoutUrl}");
                using var httpClient = new HttpClient();
                try
                {
                    await httpClient.GetAsync(logoutUrl);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Logout URL call error: {ex.Message}");
                }
            }
            else
            {
                await _apiService.LogoutAsync();
            }

            await HttpClientManager.ResetHttpClientAsync();
            UserCredentialsService.Instance.Clear();

            var passwordService = new PasswordSecurityService();
            var lastUsername = await passwordService.GetLastUsernameAsync();
            if (!string.IsNullOrEmpty(lastUsername))
            {
                await passwordService.ClearPasswordAsync(lastUsername);
                await passwordService.ClearSecurityAnswerAsync(lastUsername);
            }

            if (Shell.Current is AppShell appShell)
            {
                appShell.SetLoginStatus(false);
                appShell.UserName.Text = "欢迎您！游客，请登录";
                appShell.UserAvatar.Source = "defalut_avatar_big.png";
            }

            await Shell.Current.GoToAsync("/login");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Logout error: {ex.Message}");
            await Shell.Current.DisplayAlert("错误", "退出失败", "确定");
        }
    }

    /// <summary>
    /// Load user profile from API
    /// </summary>
    [RelayCommand]
    public async Task LoadProfileAsync()
    {
        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var profile = await _apiService.GetUserProfileAsync();

            if (profile != null)
            {
                await LoadProfileImagesAsync(profile);
                ProfileInfo = profile;

                HasMedals = profile.Medals?.Count > 0;
            }
            else
            {
                ErrorMessage = "Failed to load profile information";
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Load profile error: {ex.Message}");
            ErrorMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static async Task LoadProfileImagesAsync(UserProfileInfo profile)
    {
        profile.AvatarSource = await ImageDataLoader.LoadAsync(profile.AvatarUrl);

        var imageLoadTasks = new List<Task>();

        if (profile.Medals != null)
        {
            imageLoadTasks.AddRange(profile.Medals.Select(async medal =>
            {
                medal.ImageSource = await ImageDataLoader.LoadAsync(medal.ImageUrl);
            }));
        }

        imageLoadTasks.AddRange(profile.ManagementGroups.Select(async group =>
        {
            group.LogoSource = await ImageDataLoader.LoadAsync(group.LogoUrl);
        }));

        imageLoadTasks.AddRange(profile.UserGroups.Select(async group =>
        {
            group.LogoSource = await ImageDataLoader.LoadAsync(group.LogoUrl);
        }));

        await Task.WhenAll(imageLoadTasks);
    }

    /// <summary>
    /// Back to previous page
    /// </summary>
    [RelayCommand]
    public async Task GoBackAsync()
    {
        await _navigationService.GoBackAsync();
    }

    /// <summary>
    /// Refresh profile data
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadProfileAsync();
    }

}
