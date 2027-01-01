using System.Windows;
using System.Windows.Controls;

namespace DecyberTools.Controls;

/// <summary>Cuadrícula que reparte el ancho en tantas columnas iguales como quepan.</summary>
public sealed class AutoGridPanel : Panel
{
    public double MinColumnWidth { get; set; } = 280;
    public double Gap { get; set; } = 8;

    private int Columns(double width)
    {
        var fit = double.IsInfinity(width) ? InternalChildren.Count : (int)((width + Gap) / (MinColumnWidth + Gap));
        return Math.Max(1, fit);
    }

    private double ColumnWidth(double width, int columns)
        => double.IsInfinity(width) ? MinColumnWidth : Math.Max(0, (width - Gap * (columns - 1)) / columns);

    protected override Size MeasureOverride(Size available)
    {
        var columns = Columns(available.Width);
        var width = ColumnWidth(available.Width, columns);
        double total = 0, row = 0;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            if (i > 0 && i % columns == 0) { total += row + Gap; row = 0; }
            InternalChildren[i].Measure(new Size(width, double.PositiveInfinity));
            row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
        }
        return new Size(double.IsInfinity(available.Width) ? columns * (width + Gap) : available.Width, total + row);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var columns = Columns(final.Width);
        var width = ColumnWidth(final.Width, columns);
        double y = 0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            double row = 0;
            for (var i = start; i < end; i++) row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
            for (var i = start; i < end; i++) InternalChildren[i].Arrange(new Rect((i - start) * (width + Gap), y, width, row));
            y += row + Gap;
        }
        return final;
    }
}
