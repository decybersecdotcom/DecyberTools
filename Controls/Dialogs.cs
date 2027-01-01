using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DecyberTools.Controls;

/// <summary>Diálogos con el mismo tema que la aplicación (MessageBox no admite modo oscuro).</summary>
public static class Dialogs
{
    public static bool Confirm(Window owner, string message, string title, string accept = "Continuar")
        => Show(owner, message, title, accept, "Cancelar");

    public static void Info(Window owner, string message, string title) => Show(owner, message, title, "Aceptar", null);

    public static void ShowText(Window owner, string text, string title)
    {
        var box = new TextBox
        {
            Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12, Padding = new Thickness(12), Margin = new Thickness(16),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalContentAlignment = VerticalAlignment.Top
        };
        AutomationProperties.SetName(box, title);
        new Window { Title = title, Width = 860, Height = 580, Owner = owner, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = box }.ShowDialog();
    }

    private static bool Show(Window owner, string message, string title, string accept, string? cancel)
    {
        var heading = new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        var body = new TextBlock { Text = message, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        body.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");

        var dialog = new Window
        {
            Title = "Decyber Tools", Owner = owner, Width = 480, SizeToContent = SizeToContent.Height, MaxHeight = 640,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var ok = new Button { Content = accept, MinWidth = 120, IsDefault = true };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        ok.Click += (_, _) => dialog.DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        buttons.Children.Add(ok);
        if (cancel is not null) buttons.Children.Add(new Button { Content = cancel, MinWidth = 120, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) });
        else ok.IsCancel = true;

        var panel = new DockPanel { Margin = new Thickness(24) };
        DockPanel.SetDock(heading, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(heading);
        panel.Children.Add(buttons);
        panel.Children.Add(new ScrollViewer { Content = body, Margin = new Thickness(0, 12, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = panel;
        return dialog.ShowDialog() == true;
    }
}
