using System.Collections.ObjectModel;
using PCBetaMAUI.Models;

namespace PCBetaMAUI.Behaviors;

public sealed class PollOptionWindowsReorderBehavior : Behavior<View>
{
    private const string DraggedOptionKey = "PollOption";
    private View? _associatedView;
    private ObservableCollection<NewThreadPollOption>? _items;
    private DragGestureRecognizer? _dragGestureRecognizer;
    private DropGestureRecognizer? _dropGestureRecognizer;

    public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(
        nameof(ItemsSource),
        typeof(ObservableCollection<NewThreadPollOption>),
        typeof(PollOptionWindowsReorderBehavior));

    public ObservableCollection<NewThreadPollOption>? ItemsSource
    {
        get => (ObservableCollection<NewThreadPollOption>?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    protected override void OnAttachedTo(View bindable)
    {
        base.OnAttachedTo(bindable);
        _associatedView = bindable;
        _items = ItemsSource;

        if (DeviceInfo.Platform != DevicePlatform.WinUI)
            return;

        _dragGestureRecognizer = new DragGestureRecognizer();
        _dragGestureRecognizer.DragStarting += OnDragStarting;
        bindable.GestureRecognizers.Add(_dragGestureRecognizer);

        _dropGestureRecognizer = new DropGestureRecognizer();
        _dropGestureRecognizer.DragOver += OnDragOver;
        _dropGestureRecognizer.Drop += OnDrop;
        bindable.GestureRecognizers.Add(_dropGestureRecognizer);
    }

    protected override void OnDetachingFrom(View bindable)
    {
        if (_dragGestureRecognizer is not null)
        {
            _dragGestureRecognizer.DragStarting -= OnDragStarting;
            bindable.GestureRecognizers.Remove(_dragGestureRecognizer);
        }

        if (_dropGestureRecognizer is not null)
        {
            _dropGestureRecognizer.DragOver -= OnDragOver;
            _dropGestureRecognizer.Drop -= OnDrop;
            bindable.GestureRecognizers.Remove(_dropGestureRecognizer);
        }

        _associatedView = null;
        _items = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (_associatedView?.BindingContext is NewThreadPollOption option)
        {
            e.Data.Properties[DraggedOptionKey] = option;
        }
        else
        {
            e.Cancel = true;
        }
    }

    private static void OnDragOver(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = e.Data.Properties.ContainsKey(DraggedOptionKey)
            ? DataPackageOperation.Copy
            : DataPackageOperation.None;
    }

    private void OnDrop(object? sender, DropEventArgs e)
    {
        var items = ItemsSource ?? _items;
        if (items is null ||
            _associatedView?.BindingContext is not NewThreadPollOption targetOption ||
            !e.Data.Properties.TryGetValue(DraggedOptionKey, out var value) ||
            value is not NewThreadPollOption draggedOption)
        {
            return;
        }

        var sourceIndex = items.IndexOf(draggedOption);
        var targetIndex = items.IndexOf(targetOption);
        if (sourceIndex >= 0 && targetIndex >= 0 && sourceIndex != targetIndex)
        {
            items.Move(sourceIndex, targetIndex);
        }
    }
}
