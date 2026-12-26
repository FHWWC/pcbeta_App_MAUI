using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Diagnostics;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;

namespace PCBetaMAUI.ViewModels;

/// <summary>
/// 指定用户资料页 ViewModel
/// </summary>
public partial class UserProfileViewModel : ObservableObject
{
    private readonly ApiService _apiService;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private UserProfileInfo? profileInfo;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private bool hasMedals;

    public string UserId { get; private set; } = string.Empty;

    public UserProfileViewModel()
    {
        _apiService = new ApiService();
        _navigationService = new NavigationService();
    }

    /// <summary>
    /// 加载指定用户的资料
    /// </summary>
    public async Task LoadProfileAsync(string userId)
    {
        UserId = userId?.Trim() ?? string.Empty;
        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var profile = await _apiService.GetUserProfileAsync(UserId);

            if (profile != null)
            {
                await LoadProfileImagesAsync(profile);
                ProfileInfo = profile;
                HasMedals = profile.Medals?.Count > 0;
            }
            else
            {
                ErrorMessage = "无法加载用户资料";
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Load user profile error: {ex.Message}");
            ErrorMessage = $"错误：{ex.Message}";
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

    [RelayCommand]
    public async Task GoBackAsync()
    {
        await _navigationService.GoBackAsync();
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (!string.IsNullOrWhiteSpace(UserId))
            await LoadProfileAsync(UserId);
    }

    [RelayCommand]
    public async Task ViewUserPostsAsync()
    {
        if (ProfileInfo == null || !long.TryParse(ProfileInfo.Uid, out var userId) || userId <= 0)
            return;

        await _navigationService.NavigateToAsync("userpost", new Dictionary<string, object>
        {
            ["uid"] = userId.ToString(),
            ["username"] = ProfileInfo.Username ?? string.Empty
        });
    }
}
