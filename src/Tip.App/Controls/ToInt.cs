using System.Globalization;
using Avalonia.Data.Converters;

namespace Tip.App.Controls;

/// <summary>Reads the number of columns from the Tag of a list.</summary>
public sealed class ToInt : IValueConverter
{
    public static readonly ToInt Instance = new();
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is int i ? i : 0;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
