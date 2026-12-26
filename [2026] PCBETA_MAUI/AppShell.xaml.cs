using PCBetaMAUI.Views;
using PCBetaMAUI.Services;
using System.Diagnostics;
using System.ComponentModel;
using System.Collections.ObjectModel;
using PCBetaMAUI.Converters; // Moved converter class into Converters namespace

namespace PCBetaMAUI
{
    public partial class AppShell : Shell
    {
        private bool _isLoggedIn = false;
        private bool _isMyNoticeVisible = false;
        private bool _isMyFavoriteVisible = false;
        private bool _isMyPostVisible = false;
        private bool _isUserViewHistoryVisible = false;
        private readonly ApiService _apiService = new();
        private readonly SemaphoreSlim _noticeRefreshLock = new(1, 1);
        private string _unreadNoticeCountText = string.Empty;

        public ObservableCollection<FlyoutMenuItem> FlyoutMenuItems { get; } = new();
        public ObservableCollection<FlyoutMenuItem> ProfileMenuItems { get; } = new();

        public string UnreadNoticeCountText
        {
            get => _unreadNoticeCountText;
            private set
            {
                if (_unreadNoticeCountText == value)
                    return;

                _unreadNoticeCountText = value;
                OnPropertyChanged(nameof(UnreadNoticeCountText));
                OnPropertyChanged(nameof(HasUnreadNotice));
                UpdateFlyoutNoticeVisibility();
            }
        }

        public bool HasUnreadNotice => !string.IsNullOrEmpty(UnreadNoticeCountText);

        public bool IsLoggedIn
        {
            get => _isLoggedIn;
            set
            {
                if (_isLoggedIn != value)
                {
                    _isLoggedIn = value;
                    IsMyNoticeVisible = value;  // 同步更新我的通知可见性
                    IsMyFavoriteVisible = value; // 同步更新我的收藏可见性
                    IsMyPostVisible=value;
                    IsUserViewHistoryVisible = value;
                    UpdateFlyoutMenuVisibility();
                    UpdateLoginUI();
                    if (value)
                        _ = RefreshUnreadNoticeCountAsync();
                    else
                        UnreadNoticeCountText = string.Empty;
                }
            }
        }

        public bool IsUserViewHistoryVisible
        {
            get => _isUserViewHistoryVisible;
            set
            {
                if (_isUserViewHistoryVisible != value)
                {
                    _isUserViewHistoryVisible = value;
                    OnPropertyChanged(nameof(IsUserViewHistoryVisible));
                }
            }
        }

        public bool IsMyNoticeVisible
        {
            get => _isMyNoticeVisible;
            set
            {
                if (_isMyNoticeVisible != value)
                {
                    _isMyNoticeVisible = value;
                    OnPropertyChanged(nameof(IsMyNoticeVisible));
                }
            }
        }

        public bool IsMyFavoriteVisible
        {
            get => _isMyFavoriteVisible;
            set
            {
                if (_isMyFavoriteVisible != value)
                {
                    _isMyFavoriteVisible = value;
                    OnPropertyChanged(nameof(IsMyFavoriteVisible));
                }
            }
        }

        public bool IsMyPostVisible
        {
            get => _isMyPostVisible;
            set
            {
                if (_isMyPostVisible != value)
                {
                    _isMyPostVisible = value;
                    OnPropertyChanged(nameof(IsMyPostVisible));
                }
            }
        }

        public AppShell()
        {
            InitializeComponent();
            Shell.SetNavBarIsVisible(this, false);
            Navigated += OnShellNavigated;

            FlyoutMenuItems.Add(new FlyoutMenuItem("论坛", "mainthread", "\uE8BD"));
            FlyoutMenuItems.Add(new FlyoutMenuItem("我的通知", "mynotice", "\uE7E7"));
            FlyoutMenuItems.Add(new FlyoutMenuItem("我的收藏", "myfavorite", "\uE728"));
            FlyoutMenuItems.Add(new FlyoutMenuItem("我发布的", "mypost", "\uE7C3"));
            ProfileMenuItems.Add(new FlyoutMenuItem("浏览记录", "userviewhistory", "\uE81C"));
            //ProfileMenuItems.Add(new FlyoutMenuItem(MyProfileShellContent.Title, "myprofile", "\uE77B"));
            UpdateFlyoutMenuVisibility();

            // ✅ 注册所有路由，包括新增的 mynotice
            Routing.RegisterRoute("login", typeof(LoginPage));
            Routing.RegisterRoute("threadlist", typeof(ThreadListPage));
            Routing.RegisterRoute("threadcontent", typeof(ThreadContentPage));
            Routing.RegisterRoute("replythread", typeof(ReplyThreadPage));
            Routing.RegisterRoute("postnewthread", typeof(PostNewThreadPage));
            Routing.RegisterRoute("editreply", typeof(EditReplyPage));
            Routing.RegisterRoute("editopreply", typeof(EditOPReplyPage));
            Routing.RegisterRoute("mynotice", typeof(MyNoticePage));  // ✅ 新增：注册我的通知页面路由
            Routing.RegisterRoute("myfavorite", typeof(MyFavoritePage)); // ✅ 新增：注册我的收藏页面路由
            Routing.RegisterRoute("mypost", typeof(Views.MyPostPage)); // 新增：我的发布页面路由
            Routing.RegisterRoute("search", typeof(SearchPage));
            Routing.RegisterRoute("myprofile", typeof(MyProfilePage));
            Routing.RegisterRoute("userpost", typeof(UserPostPage));
            Routing.RegisterRoute("userprofile", typeof(UserProfilePage));
            Routing.RegisterRoute("userblocksettings", typeof(UserBlockSettingPage));
            Routing.RegisterRoute("userviewhistory", typeof(UserViewHistoryPage));

        }

        private async void OnUserAvatarTapped(object? sender, TappedEventArgs e)
        {
            await Shell.Current.GoToAsync("myprofile");
            Shell.Current.FlyoutIsPresented = false;
        }

        private void UpdateLoginUI()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                // Update button visibility based on login status
                var loginButton = this.FindByName<Button>("LoginButton");

                if (loginButton != null)
                    loginButton.IsVisible = !_isLoggedIn;

                Debug.WriteLine($"✅ 登录状态已更新: {_isLoggedIn}，我的通知可见性: {_isMyNoticeVisible}, 我的收藏可见性: {_isMyFavoriteVisible}");
            });
        }

        public void SetLoginStatus(bool isLoggedIn)
        {
            IsLoggedIn = isLoggedIn;
        }

        private void UpdateFlyoutMenuVisibility()
        {
            foreach (var item in FlyoutMenuItems)
            {
                item.IsVisible = item.Route == "mainthread" || IsLoggedIn;
            }

            foreach (var item in ProfileMenuItems)
            {
                item.IsVisible = IsLoggedIn;
            }

            UpdateFlyoutNoticeVisibility();
        }

        private void UpdateFlyoutNoticeVisibility()
        {
            foreach (var item in FlyoutMenuItems)
            {
                item.IsUnreadNoticeVisible = item.Route == "mynotice" && HasUnreadNotice;
            }
        }

        private async void OnFlyoutMenuSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not FlyoutMenuItem item)
                return;

            if (sender is CollectionView collectionView)
                collectionView.SelectedItem = null;

            Shell.Current.FlyoutIsPresented = false;
            await Shell.Current.GoToAsync($"//{item.Route}");
        }

        private async void OnFlyoutMenuItemTapped(object? sender, TappedEventArgs e)
        {
            if (sender is not BindableObject bindable || bindable.BindingContext is not FlyoutMenuItem item)
                return;

            Shell.Current.FlyoutIsPresented = false;
            await Shell.Current.GoToAsync($"//{item.Route}");
        }

        private async void OnShellNavigated(object? sender, ShellNavigatedEventArgs e)
        {
            await RefreshUnreadNoticeCountAsync();
        }

        private async Task RefreshUnreadNoticeCountAsync()
        {
            await _noticeRefreshLock.WaitAsync();
            try
            {
                if (!IsLoggedIn || string.IsNullOrWhiteSpace(UserCredentialsService.Instance.UserId))
                {
                    UnreadNoticeCountText = string.Empty;
                    return;
                }

                var count = await _apiService.GetUnreadNoticeCountAsync(UserCredentialsService.Instance.UserId);
                UnreadNoticeCountText = count > 0 ? $"（{count}）" : string.Empty;
                Debug.WriteLine($"Unread notice count updated: {count}");
            }
            catch (Exception ex)
            {
                UnreadNoticeCountText = string.Empty;
                Debug.WriteLine($"Refresh unread notice count error: {ex.Message}");
            }
            finally
            {
                _noticeRefreshLock.Release();
            }
        }

        private async void OnLoginButtonClicked(object sender, EventArgs e)
        {
            Shell.Current.FlyoutIsPresented = false;
            await Shell.Current.GoToAsync("/login");
        }

    public sealed class FlyoutMenuItem : INotifyPropertyChanged
    {
        private bool _isVisible;
        private bool _isUnreadNoticeVisible;

        public FlyoutMenuItem(string title, string route, string glyph)
        {
            Title = title;
            Route = route;
            Glyph = glyph;
        }

        public string Title { get; }
        public string Route { get; }
        public string Glyph { get; }

        public bool IsUnreadNoticeVisible
        {
            get => _isUnreadNoticeVisible;
            set
            {
                if (_isUnreadNoticeVisible == value)
                    return;

                _isUnreadNoticeVisible = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUnreadNoticeVisible)));
            }
        }

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value)
                    return;

                _isVisible = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
    }
}
