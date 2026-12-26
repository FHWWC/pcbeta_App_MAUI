using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace PCBetaMAUI.Converters;

public class BoolToPostTypeTextColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is true ? Colors.White : (Application.Current?.RequestedTheme == AppTheme.Dark
            ? Color.FromArgb("#5DADE2")
            : Color.FromArgb("#1985DB"));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
