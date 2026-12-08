using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PadPeek.UI.Converters;

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type t, object p, CultureInfo c) => Binding.DoNothing;
}

public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type t, object p, CultureInfo c) => Binding.DoNothing;
}

/// <summary>Radio-button helper: checked when value.ToString() == parameter; writes back the parameter.</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        string.Equals(value?.ToString(), p?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object value, Type t, object p, CultureInfo c)
    {
        if (value is not true || p is null) return Binding.DoNothing;
        string s = p.ToString()!;
        if (t == typeof(int) && int.TryParse(s, out int i)) return i;
        if (t.IsEnum) return Enum.Parse(t, s);
        return s;
    }
}

/// <summary>Visible when the bound number is 0.</summary>
public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is int i && i == 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type t, object p, CultureInfo c) => Binding.DoNothing;
}

/// <summary>True when the bound <see cref="Core.Buttons"/> has the flag named by the parameter.</summary>
public sealed class FlagConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is Core.Buttons b && Enum.TryParse<Core.Buttons>(p?.ToString(), out var flag) && (b & flag) != 0;

    public object ConvertBack(object value, Type t, object p, CultureInfo c) => Binding.DoNothing;
}
