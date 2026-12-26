using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PCBetaMAUI.ViewModels;

public partial class ReportPopupViewModel : ObservableObject
{
    private readonly Func<string, Task> _submitAsync;
    private readonly Func<Task> _closeAsync;

    public string UserName { get; }
    public string UserId { get; }
    public string PostId { get; }
    public string FloorNumber { get; }

    private string _reason = string.Empty;
    private string _validationMessage = string.Empty;

    public string Reason
    {
        get => _reason;
        set => SetProperty(ref _reason, value);
    }

    public string ValidationMessage
    {
        get => _validationMessage;
        private set => SetProperty(ref _validationMessage, value);
    }

    public ReportPopupViewModel(
        string userName,
        string userId,
        string postId,
        string floorNumber,
        Func<string, Task> submitAsync,
        Func<Task> closeAsync)
    {
        UserName = userName;
        UserId = userId;
        PostId = postId;
        FloorNumber = floorNumber;
        _submitAsync = submitAsync;
        _closeAsync = closeAsync;
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        await _closeAsync();
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (string.IsNullOrWhiteSpace(Reason))
        {
            ValidationMessage = "举报理由不能为空。";
            return;
        }

        ValidationMessage = string.Empty;
        await _closeAsync();
        await _submitAsync(Reason.Trim());
    }
}
