using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace DecyberTools.Controls;

/// <summary>Traduce un estado o nivel de riesgo a una familia de color.</summary>
public sealed class StatusKindConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (value as string) switch
    {
        "Instalado" or "Aplicado" or "Correcto" or "Recomendado" or "Seguro" => "Success",
        "Disponible" or "Prescindible" or "Ejecutando" or "Instalando…" or "Actualizando…" or "Descargada" or "Cambio disponible" or "Pendiente" => "Info",
        "Error" or "Bloqueado" => "Critical",
        "Avanzado" or "Sin actualizar" or "Parcial" or "Revisar" or "Versión desconocida" or "Migración pendiente" or "Intervención manual" => "Caution",
        string s when s.StartsWith("Descargando", StringComparison.Ordinal) || s.StartsWith("Instalando", StringComparison.Ordinal) => "Info",
        string s when s.StartsWith("Requiere", StringComparison.Ordinal) || s.EndsWith("pendiente", StringComparison.Ordinal) => "Caution",
        _ => "Neutral"
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InitialConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => (value as string)?.FirstOrDefault(char.IsLetterOrDigit) is char c and not '\0' ? char.ToUpper(c, culture).ToString() : "?";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Color estable por nombre; todos mantienen contraste suficiente con la letra blanca.</summary>
public sealed class MonogramBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush[] Palette = new[] { "#0F6CBD", "#0E7A5F", "#8A3FA0", "#B4461E", "#4F5BC4", "#A12B5E", "#3E6B1F", "#5C6470" }
        .Select(hex => { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }).ToArray();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var hash = 17;
        foreach (var c in value as string ?? "") hash = unchecked(hash * 31 + c);
        return Palette[(hash & int.MaxValue) % Palette.Length];
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ZeroToVisibleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is 0 ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
