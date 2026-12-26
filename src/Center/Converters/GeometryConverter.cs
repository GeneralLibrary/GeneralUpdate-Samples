using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Center.Converters;

/// <summary>
/// 字符串 SVG path data → <see cref="StreamGeometry"/>（矢量图标绑定用）。
/// </summary>
public sealed class GeometryConverter : IValueConverter
{
    public static GeometryConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string { Length: > 0 } data ? StreamGeometry.Parse(data) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
