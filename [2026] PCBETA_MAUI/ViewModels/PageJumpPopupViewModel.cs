using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PCBetaMAUI.ViewModels;

public partial class PageJumpPopupViewModel : ObservableObject
{
    private readonly Func<int, Task> _confirmPageAsync;
    private readonly Func<Task> _closePopupAsync;

    public IReadOnlyList<int> PageNumbers { get; }

    [ObservableProperty]
    private int selectedPage;

    public PageJumpPopupViewModel(
        int currentPage,
        int totalPage,
        Func<int, Task> confirmPageAsync,
        Func<Task> closePopupAsync)
    {
        var pageCount = Math.Max(1, totalPage);
        PageNumbers = Enumerable.Range(1, pageCount).ToArray();
        SelectedPage = Math.Clamp(currentPage, 1, pageCount);
        _confirmPageAsync = confirmPageAsync;
        _closePopupAsync = closePopupAsync;
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        await _closePopupAsync();
        await _confirmPageAsync(SelectedPage);
    }

    [RelayCommand]
    private Task CancelAsync()
    {
        return _closePopupAsync();
    }
}
