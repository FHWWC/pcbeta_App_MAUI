using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Controls;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;

namespace PCBetaMAUI.ViewModels;

/// <summary>
/// ViewModel for thread list page showing threads in a specific forum/board
/// </summary>
public partial class ThreadListViewModel : ObservableObject
{
    private readonly ApiService _apiService;
    private readonly INavigationService _navigationService;
    private readonly UserBlockService _userBlockService = UserBlockService.Instance;
    private string? _currentBoardId;
    private int _currentPage = 1;
    private bool _isUserLoggedIn = false;
    private string? _lastThreadListXml = string.Empty;

    [ObservableProperty]
    private string boardName = "论坛";

    [ObservableProperty]
    private ObservableCollection<ThreadInfo> stickyThreads = new();

    [ObservableProperty]
    private ObservableCollection<ThreadInfo> threads = new();

    [ObservableProperty]
    private ObservableCollection<ForumSection> subForums = new();

    [ObservableProperty]
    private bool isLoading = false;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private bool hasThreads = false;

    [ObservableProperty]
    private bool hasStickyThreads = false;

    [ObservableProperty]
    private bool hasRegularThreads = false;

    [ObservableProperty]
    private bool hasStandardThreads = false;

    [ObservableProperty]
    private bool hasSubForums = false;

    [ObservableProperty]
    private bool isPhotoForum = false;

    [ObservableProperty]
    private bool canGoToPreviousPage = false;

    [ObservableProperty]
    private bool canGoToNextPage = false;

    [ObservableProperty]
    private int currentPage = 1;

    [ObservableProperty]
    private bool isStickyExpanded = true;

    [ObservableProperty]
    private bool isThreadsExpanded = true;

    public ThreadListViewModel()
    {
        _apiService = new ApiService();
        _navigationService = new NavigationService();
    }

    /// <summary>
    /// Initializes the view model with board ID
    /// </summary>
    public async Task InitializeAsync(string boardId, string forumName, int pageNum = 1)
    {
        _currentBoardId = boardId;
        IsPhotoForum = string.Equals(boardId?.Trim(), "photo", StringComparison.OrdinalIgnoreCase);
        BoardName = forumName;
        _currentPage = pageNum;
        CurrentPage = pageNum;

        await LoadThreadsAsync();
    }

    /// <summary>
    /// Loads threads for the current board
    /// </summary>
    [RelayCommand]
    public async Task LoadThreadsAsync()
    {
        if (string.IsNullOrEmpty(_currentBoardId))
        {
            ErrorMessage = "板块ID为空！";
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;

        try
        {
            var allThreads = await _apiService.GetThreadListAsync(_currentBoardId, _currentPage);

            SubForums.Clear();
            foreach (var subForum in _apiService.LastSubForums)
            {
                SubForums.Add(subForum);
            }
            await Task.WhenAll(SubForums.Select(LoadForumLogoAsync));

            // ✅ 改进：从 ApiService 获取保存的 XML 内容来检测登录状态
            _lastThreadListXml = _apiService.LastPageContent;
            DetectLoginStatus(_lastThreadListXml);

            var blockedUserIds = await _userBlockService.GetEnabledBlockedUserIdsAsync();
            allThreads = allThreads
                .Where(thread => string.IsNullOrWhiteSpace(thread.AuthorId) || !blockedUserIds.Contains(thread.AuthorId))
                .ToList();

            //  改进：分别处理置顶帖和普通帖子
            var stickyList = allThreads.Where(t => t.IsSticky).ToList();
            var regularList = allThreads.Where(t => !t.IsSticky && t.Id != "ERROR").ToList();

            await Task.WhenAll(stickyList.Concat(regularList).Select(LoadStampSourceAsync));
            await Task.WhenAll(regularList.Where(thread => thread.IsPhotoLayout).Select(LoadCoverImageSourceAsync));

            // 检查是否有错误
            var errorThread = allThreads.FirstOrDefault(t => t.Id == "ERROR");
            if (errorThread != null)
            {
                HasThreads = false;
                HasStickyThreads = false;
                HasRegularThreads = false;
                HasSubForums = false;
                CanGoToPreviousPage = false;
                CanGoToNextPage = false;
                ErrorMessage = errorThread.Title;
                return;
            }

            //  更新置顶帖集合
            StickyThreads.Clear();
            foreach (var thread in stickyList)
            {
                StickyThreads.Add(thread);
            }

            //  更新普通帖子集合
            Threads.Clear();
            foreach (var thread in regularList)
            {
                Threads.Add(thread);
            }

            HasStickyThreads = StickyThreads.Count > 0;
            HasRegularThreads = Threads.Count > 0;
            HasStandardThreads = HasRegularThreads && !IsPhotoForum;
            HasSubForums = SubForums.Count > 0;
            HasThreads = HasStickyThreads || HasRegularThreads || HasSubForums;

            // Update pagination buttons
            CanGoToPreviousPage = _currentPage > 1;
            CanGoToNextPage = regularList.Count > 0; // Simplified: assume there's a next page if we got results

            if (!HasThreads && _currentPage == 1)
            {
                ErrorMessage = "未获取到数据";
            }

            Debug.WriteLine($" 线程已加载 - 置顶帖: {StickyThreads.Count}, 普通帖: {Threads.Count}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Load threads error: {ex.Message}");
            ErrorMessage = $"加载数据失败，原因： {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static async Task LoadCoverImageSourceAsync(ThreadInfo thread)
    {
        var coverUrl = thread.CoverImageUrl?.Trim();
        if (string.IsNullOrEmpty(coverUrl))
            return;

        if (!Uri.TryCreate(coverUrl, UriKind.Absolute, out var coverUri) ||
            (coverUri.Scheme != Uri.UriSchemeHttp && coverUri.Scheme != Uri.UriSchemeHttps))
        {
            coverUrl = ApiService.BaseUrl.TrimEnd('/') + "/" + coverUrl.TrimStart('/');
        }

        try
        {
            var imageSource = await ImageDataLoader.LoadAsync(coverUrl);
            if (imageSource != null)
            {
                thread.CoverImageSource = imageSource;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Photo cover image loading failed: {coverUrl}, {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task SelectSubForumAsync(ForumSection subForum)
    {
        if (subForum == null || string.IsNullOrWhiteSpace(subForum.Id))
        {
            ErrorMessage = "Invalid subforum selected";
            return;
        }

        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "boardId", subForum.Id },
                { "forumName", subForum.Name ?? "Forum" }
            };

            await _navigationService.NavigateToAsync("threadlist", parameters);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Select subforum error: {ex.Message}");
            ErrorMessage = "Failed to navigate to subforum";
        }
    }

    private static async Task LoadStampSourceAsync(ThreadInfo thread)
    {
        var stampUrl = thread.StampUrl?.Trim();
        if (string.IsNullOrEmpty(stampUrl))
            return;

        var isAbsoluteHttpUrl = Uri.TryCreate(stampUrl, UriKind.Absolute, out var absoluteUri) &&
                                (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps);

        if (isAbsoluteHttpUrl)
        {
            // 已经是绝对 URL，不再重复拼接论坛基地址。
        }
        else if (stampUrl.StartsWith("//", StringComparison.Ordinal))
        {
            stampUrl = "https:" + stampUrl;
        }
        else if (stampUrl.StartsWith("/", StringComparison.Ordinal) ||
                 stampUrl.Contains("/", StringComparison.Ordinal))
        {
            stampUrl = ApiService.BaseUrl.TrimEnd('/') + "/" + stampUrl.TrimStart('/');
        }

        try
        {
            var imageSource = await ImageDataLoader.LoadAsync(stampUrl);
            if (imageSource != null)
            {
                thread.StampSource = imageSource;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Stamp image loading failed: {stampUrl}, {ex.Message}");
        }
    }

    private static async Task LoadForumLogoAsync(ForumSection forum)
    {
        var logoUrl = forum.LogoUrl?.Trim();
        if (string.IsNullOrEmpty(logoUrl))
            return;

        var isAbsoluteHttpUrl = Uri.TryCreate(logoUrl, UriKind.Absolute, out var absoluteUri) &&
                                (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps);

        if (isAbsoluteHttpUrl)
        {
            // 已经是绝对 URL，不再重复拼接论坛基地址。
        }
        else if (logoUrl.StartsWith("//", StringComparison.Ordinal))
        {
            logoUrl = "https:" + logoUrl;
        }
        else if (logoUrl.StartsWith("/", StringComparison.Ordinal) ||
                 logoUrl.Contains("/", StringComparison.Ordinal))
        {
            logoUrl = ApiService.BaseUrl.TrimEnd('/') + "/" + logoUrl.TrimStart('/');
        }

        if (!Uri.TryCreate(logoUrl, UriKind.Absolute, out var uri))
        {
            forum.LogoSource = ImageSource.FromFile(logoUrl);
            return;
        }

        if (!Uri.TryCreate(logoUrl, UriKind.Absolute, out uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            var imageSource = await ForumLogoCache.LoadAsync(logoUrl);
            if (imageSource != null)
            {
                forum.LogoSource = imageSource;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Subforum logo loading failed: {logoUrl}, {ex.Message}");
        }
    }

    /// <summary>
    /// Navigates to the thread content page for the selected thread
    /// </summary>
    [RelayCommand]
    public async Task SelectThreadAsync(ThreadInfo thread)
    {
        if (thread == null || string.IsNullOrEmpty(thread.Id))
        {
            ErrorMessage = "Invalid thread selected";
            return;
        }

        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "threadId", thread.Id },
                { "threadTitle", thread.Title ?? "Thread" },
                { "forumId", _currentBoardId ?? string.Empty },
                                { "boardName", BoardName }
            };

            Debug.WriteLine($"📝 SelectThreadAsync - threadId: {thread.Id}, forumId: {_currentBoardId}");
            await _navigationService.NavigateToAsync("threadcontent", parameters);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Select thread error: {ex.Message}");
            ErrorMessage = "Failed to navigate to thread";
        }
    }

    /// <summary>
    /// Goes to the next page of threads
    /// </summary>
    [RelayCommand]
    public async Task NextPageAsync()
    {
        _currentPage++;
        CurrentPage = _currentPage;
        await LoadThreadsAsync();
    }

    /// <summary>
    /// Goes to the previous page of threads
    /// </summary>
    [RelayCommand]
    public async Task PreviousPageAsync()
    {
        if (_currentPage > 1)
        {
            _currentPage--;
            CurrentPage = _currentPage;
            await LoadThreadsAsync();
        }
    }

    /// <summary>
    /// Goes back to the main forum page
    /// </summary>
    [RelayCommand]
    public async Task GoBackAsync()
    {
        await _navigationService.GoBackAsync();
    }

    /// <summary>
    /// Refreshes the current page
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadThreadsAsync();
    }

    /// <summary>
    /// Toggles the sticky threads section expand/collapse state
    /// </summary>
    [RelayCommand]
    public void ToggleStickyExpanded()
    {
        IsStickyExpanded = !IsStickyExpanded;
    }

         /// <summary>
         /// Toggles the regular threads section expand/collapse state
         /// </summary>
         [RelayCommand]
         public void ToggleThreadsExpanded()
         {
             IsThreadsExpanded = !IsThreadsExpanded;
         }

         /// <summary>
         /// Post new thread - check login status and navigate accordingly
         /// </summary>
         [RelayCommand]
         public async Task PostNewThreadAsync()
         {
             Debug.WriteLine($"[PostNewThread] 用户点击发新帖按钮，登录状态: {_isUserLoggedIn}");

             // 检查登录状态
             if (!_isUserLoggedIn)
             {
                 Debug.WriteLine("[PostNewThread] 用户未登录，重定向到登录页面");
                 await _navigationService.NavigateToAsync("login");
                 return;
             }

             // 用户已登录，导航到发帖页面
             Debug.WriteLine($"[PostNewThread] 用户已登录，导航到发帖页面: boardId={_currentBoardId}, boardName={BoardName}");

             var parameters = new Dictionary<string, object>
             {
                 { "boardId", _currentBoardId ?? string.Empty },
                 { "boardName", BoardName }
             };

             await _navigationService.NavigateToAsync("postnewthread", parameters);
         }

         /// <summary>
         /// Detects login status from the thread list XML response
         /// If ">登录</a>" is found, user is NOT logged in
         /// </summary>
         private void DetectLoginStatus(string? xmlResponse)
         {
              if (ApiService.IsAccessChallengeResponse(xmlResponse))
              {
                  _isUserLoggedIn = false;
                  Debug.WriteLine("[LoginDetection] 检测到空响应或 JavaScript 访问校验页，不能判定为已登录");
                  return;
              }

              if (ApiService.IsUnauthenticatedResponse(xmlResponse))
             {
                 _isUserLoggedIn = false;
                  Debug.WriteLine("[LoginDetection] 响应包含未登录标记");
                 return;
             }

              _isUserLoggedIn = true;

             Debug.WriteLine($"[LoginDetection] 登录检测完成: {(_isUserLoggedIn ? "✅ 已登录" : "❌ 未登录")}");
             Debug.WriteLine($"[LoginDetection] 关键字符检查: {(_isUserLoggedIn ? "不包含" : "包含")} '>登录</a>'");

        /*
             var (success, _) = await _apiService.LoginAsync(
        UserCredentialsService.Instance.Username,
        UserCredentialsService.Instance.Password
    );
    
    if (success)
    {
        threadContent = await _apiService.GetThreadContentAsync(_currentThreadId, _currentPage);
    }
         */
    }
}


