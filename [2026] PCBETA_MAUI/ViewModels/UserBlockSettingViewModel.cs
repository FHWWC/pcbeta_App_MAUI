using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using PCBetaMAUI.Models;
using PCBetaMAUI.Services;

namespace PCBetaMAUI.ViewModels;

public partial class UserBlockSettingViewModel : ObservableObject
{
    private readonly UserBlockService _service = UserBlockService.Instance;
    private readonly IAlertService _alertService = new AlertService();

    public ObservableCollection<UserBlockItem> Blocks { get; } = new();

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool allSelectedCheck;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            Blocks.Clear();
            foreach (var entity in await _service.GetCurrentUserBlocksAsync())
            {
                var item = new UserBlockItem(entity)
                {
                    IsEnabled = entity.IsEnabled,
                    Remark = entity.Remark
                };
                item.PropertyChanged += ItemPropertyChanged;
                Blocks.Add(item);
            }
            AllSelectedCheck = false;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"加载屏蔽列表失败：{ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnAllSelectedCheckChanged(bool value)
    {
        foreach (var item in Blocks)
            item.IsSelected = value;
    }

    [RelayCommand]
    public async Task DeleteSelectedAsync()
    {
        var selected = Blocks.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0)
        {
            await _alertService.DisplayAlertAsync("提示", "请先选择要删除的屏蔽规则。", "确定");
            return;
        }
        if (!await _alertService.DisplayConfirmAsync("确认删除", $"确定删除选中的 {selected.Count} 条屏蔽规则吗？", "删除", "取消"))
            return;

        await _service.DeleteAsync(selected.Select(x => x.Id));
        await LoadAsync();
    }

    [RelayCommand]
    public async Task EditRemarkAsync(UserBlockItem? item)
    {
        if (item == null)
            return;
        var page = Application.Current?.MainPage;
        if (page == null)
            return;
        var value = await page.DisplayPromptAsync("修改备注", $"用户：{item.BlockedUserName}（UID: {item.BlockedUserId}）", "保存", "取消", "备注", initialValue: item.Remark);
        if (value == null)
            return;
        item.Remark = value;
        await _service.UpdateAsync(item.Entity);
    }

    private async void ItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not UserBlockItem item)
            return;
        item.Entity.IsEnabled = item.IsEnabled;
        item.Entity.Remark = item.Remark ?? string.Empty;
        if (e.PropertyName == nameof(UserBlockItem.IsEnabled) || e.PropertyName == nameof(UserBlockItem.Remark))
            await _service.UpdateAsync(item.Entity);
    }
}
