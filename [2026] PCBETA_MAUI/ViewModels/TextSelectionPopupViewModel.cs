using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PCBetaMAUI.ViewModels;

public partial class TextSelectionPopupViewModel : ObservableObject
{
    private readonly Func<Task> _closePopupAsync;

    private string _text = string.Empty;
    private int _cursorPosition;
    private int _selectionLength;

    public string Text
    {
        get => _text;
        set => SetProperty(ref _text, value);
    }

    public int CursorPosition
    {
        get => _cursorPosition;
        set => SetProperty(ref _cursorPosition, value);
    }

    public int SelectionLength
    {
        get => _selectionLength;
        set => SetProperty(ref _selectionLength, value);
    }

    public TextSelectionPopupViewModel(string text, Func<Task> closePopupAsync)
    {
        Text = text ?? string.Empty;
        _closePopupAsync = closePopupAsync;
    }

    [RelayCommand]
    private async Task CopySelectedAsync()
    {
        var content = Text ?? string.Empty;
        var start = Math.Clamp(CursorPosition, 0, content.Length);
        var length = Math.Clamp(SelectionLength, 0, content.Length - start);
        var selectedText = length > 0 ? content.Substring(start, length) : content;

        if (!string.IsNullOrEmpty(selectedText))
            await Clipboard.SetTextAsync(selectedText);
    }

    [RelayCommand]
    private async Task CopyAllAsync()
    {
        if (!string.IsNullOrEmpty(Text))
            await Clipboard.SetTextAsync(Text);
    }

    [RelayCommand]
    private Task CloseAsync()
    {
        return _closePopupAsync();
    }
}
