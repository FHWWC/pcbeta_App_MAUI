using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;
using System.Collections.ObjectModel;

namespace PCBetaMAUI.ViewModels;

public partial class UserViewHistoryViewModel : ObservableObject
{
    private const int PageSize = 50;
    private readonly UserViewHistoryService _service = UserViewHistoryService.Instance;
    private readonly IAlertService _alertService = new AlertService();
    private readonly INavigationService _navigationService = new NavigationService();
    private List<UserViewHistoryItem> _allItems = new();
    private List<UserViewHistoryItem> _filteredItems = new();
    private string _activeSearchText = string.Empty;

    public ObservableCollection<UserViewHistoryItem> Items { get; } = new();

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool allSelectedCheck;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private int currentPage = 1;

    [ObservableProperty]
    private int totalPages;

    [ObservableProperty]
    private bool canGoPrevious;

    [ObservableProperty]
    private bool canGoNext;

    [ObservableProperty]
    private string pageDisplay = "第 0 / 0 页";

    partial void OnAllSelectedCheckChanged(bool value)
    {
        foreach (var item in Items)
            item.IsSelected = value;
    }
    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            var histories = await _service.GetCurrentUserAsync();
            _allItems = histories.Select(x => new UserViewHistoryItem(x)).ToList();
            CurrentPage = 1;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"加载浏览记录失败：{ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public Task SearchAsync()
    {
        _activeSearchText = SearchText?.Trim() ?? string.Empty;
        CurrentPage = 1;
        ApplyFilter();
        return Task.CompletedTask;
    }

    [RelayCommand]
    public Task PreviousPageAsync()
    {
        if (CanGoPrevious)
        {
            CurrentPage--;
            UpdatePageItems();
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    public Task NextPageAsync()
    {
        if (CanGoNext)
        {
            CurrentPage++;
            UpdatePageItems();
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteSelectedAsync()
    {
        var selected = _allItems.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0)
        {
            await _alertService.DisplayAlertAsync("提示", "请先选择要删除的浏览记录。", "确定");
            return;
        }

        if (!await _alertService.DisplayConfirmAsync(
                "确认删除",
                $"确定删除选中的 {selected.Count} 条浏览记录吗？",
                "删除",
                "取消"))
            return;

        IsLoading = true;
        try
        {
            await _service.DeleteAsync(selected.Select(x => x.Id));
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"删除浏览记录失败：{ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    public async Task SelectHistoryAsync(UserViewHistoryItem? item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.ThreadID))
            return;

        await _navigationService.NavigateToAsync("threadcontent", new Dictionary<string, object>
        {
            ["threadId"] = item.ThreadID,
            ["threadTitle"] = item.ThreadTitle,
            ["boardName"] = item.ThreadCategory
        });
    }

    private void ApplyFilter()
    {
        var filtered = string.IsNullOrWhiteSpace(_activeSearchText)
            ? _allItems
            : _allItems.Where(x =>
                x.ThreadTitle.Contains(_activeSearchText, StringComparison.OrdinalIgnoreCase) ||
                x.ThreadOwnerName.Contains(_activeSearchText, StringComparison.OrdinalIgnoreCase)).ToList();

        _filteredItems = filtered.ToList();
        TotalPages = _filteredItems.Count == 0
            ? 0
            : (int)Math.Ceiling(_filteredItems.Count / (double)PageSize);
        CurrentPage = TotalPages == 0
            ? 1
            : Math.Clamp(CurrentPage, 1, TotalPages);
        UpdatePageItems();
    }

    private void UpdatePageItems()
    {
        var pageItems = TotalPages == 0
            ? Enumerable.Empty<UserViewHistoryItem>()
            : _filteredItems
                .Skip((CurrentPage - 1) * PageSize)
                .Take(PageSize);

        Items.Clear();
        foreach (var item in pageItems)
            Items.Add(item);

        CanGoPrevious = CurrentPage > 1;
        CanGoNext = TotalPages > 0 && CurrentPage < TotalPages;
        PageDisplay = TotalPages == 0
            ? "第 0 / 0 页"
            : $"第 {CurrentPage} / {TotalPages} 页";
        AllSelectedCheck = Items.Count > 0 && Items.All(x => x.IsSelected);
    }
}
