using System.Windows;
using System.Windows.Controls;
using DecyberTools.Services;

namespace DecyberTools.Controls;

/// <summary>Icono original del programa. Mientras se busca, o si no lo tiene, muestra su inicial.</summary>
public sealed class AppIcon : ContentControl
{
    public static readonly DependencyProperty AppIdProperty = DependencyProperty.Register(nameof(AppId), typeof(string), typeof(AppIcon), new("", OnChanged));
    public static readonly DependencyProperty AppNameProperty = DependencyProperty.Register(nameof(AppName), typeof(string), typeof(AppIcon), new("", OnChanged));
    public string AppId { get => (string)GetValue(AppIdProperty); set => SetValue(AppIdProperty, value); }
    public string AppName { get => (string)GetValue(AppNameProperty); set => SetValue(AppNameProperty, value); }

    private bool _pending;

    public AppIcon()
    {
        Focusable = false; VerticalAlignment = VerticalAlignment.Center;
        Loaded += (_, _) => Request();
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var icon = (AppIcon)d;
        if (icon.IsLoaded) icon.Request();
    }

    private void Request()
    {
        if (_pending) return;
        _pending = true; // las dos propiedades llegan seguidas: se busca una sola vez
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind, Update);
    }

    private async void Update()
    {
        _pending = false;
        var (id, name) = (AppId ?? "", AppName ?? "");
        if (AppIcons.GetBundled(id) is { } bundled) { Show(bundled, "AppImage"); return; }
        Show(name, "Monogram");
        if (id.Length == 0) return;
        var found = await Task.Run(() => AppIcons.FindInstalled(id, name));
        // Las listas reutilizan los elementos: puede que ya represente a otro programa.
        if (found is not null && id == AppId && name == AppName) Show(found, "AppImage");
    }

    private void Show(object content, string template)
    {
        // Fuera de la ventana no hay plantillas. Al volver a mostrarse, Loaded lo repite.
        if (TryFindResource(template) is not DataTemplate found) return;
        ContentTemplate = found;
        Content = content;
    }
}
