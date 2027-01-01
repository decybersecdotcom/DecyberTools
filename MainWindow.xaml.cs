using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.Json;
using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Controls.Primitives;
using DecyberTools.Controls;
using DecyberTools.Models;
using DecyberTools.Services;
using System.IO;

namespace DecyberTools;

public partial class MainWindow : Window
{
    private readonly WingetService _winget = new();
    private readonly StorageService _storage = new();
    private readonly TweakService _tweaks = new();
    private readonly WindowsImprovementService _improvements = new();
    private string _networkOutput = "";
    private readonly RepairService _repairs = new();
    private readonly StringBuilder _log = new();
    private AppSettings _settings;
    private bool _busy;
    private bool _installedLoaded;
    private bool _updatesChecked;
    private bool _loadingSettings;
    private readonly HashSet<string> _ignoredUpdateApps;
    private readonly HashSet<string> _ignoredUpdateVersions;
    private bool _queuePaused;
    private HashSet<string>? _pack;
    private bool _installedWaiting;
    private bool _queueCancelled;

    public ObservableCollection<PackageUpdate> Updates { get; } = new();
    public ObservableCollection<SoftwareItem> Catalog { get; } = new();
    public ObservableCollection<SoftwareItem> SearchResults { get; } = new();
    public ObservableCollection<InstalledPackage> InstalledPackages { get; } = new();
    public ObservableCollection<HistoryEntry> History { get; } = new();
    public ObservableCollection<TweakOption> TweakOptions { get; } = new();
    public ObservableCollection<RepairAction> RepairActions { get; } = new();
    public ObservableCollection<OperationItem> Operations { get; } = new();
    public ObservableCollection<TcpImprovementItem> TcpSettings { get; } = new();
    public ObservableCollection<WindowsOptimizationItem> WindowsOptimizations { get; } = new();
    public ICollectionView CatalogView { get; }
    public ICollectionView InstalledView { get; }
    public ICollectionView TweakView { get; }

    public MainWindow()
    {
        InitializeComponent();
        BuildTcpSettings();
        BuildWindowsOptimizations();
        _settings = _storage.LoadSettings();
        _ignoredUpdateApps = _storage.LoadIgnoredUpdateApps();
        _ignoredUpdateVersions = _storage.LoadIgnoredUpdateVersions();
        foreach (var item in SoftwareCatalog.Create()) { item.PropertyChanged += SoftwareItem_PropertyChanged; Catalog.Add(item); }
        CategoryComboBox.Items.Add("Todas las categorías");
        foreach (var category in Catalog.Select(x => x.Category).Distinct().OrderBy(x => x)) CategoryComboBox.Items.Add(category);
        CategoryComboBox.SelectedIndex = 0;
        CatalogView = CollectionViewSource.GetDefaultView(Catalog);
        CatalogView.Filter = FilterCatalog;
        CatalogView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SoftwareItem.Category)));
        InstalledView = CollectionViewSource.GetDefaultView(InstalledPackages);
        InstalledView.Filter = FilterInstalled;
        foreach (var entry in _storage.LoadHistory().OrderByDescending(x => x.Date)) History.Add(entry);
        var favoriteIds = _storage.LoadTweakFavorites().Select(_tweaks.Canonical).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var option in _tweaks.CreateOptions())
        {
            option.IsFavorite = favoriteIds.Contains(option.Id);
            option.PropertyChanged += TweakOption_PropertyChanged;
            TweakOptions.Add(option);
        }
        foreach (var action in _repairs.CreateActions()) RepairActions.Add(action);
        TweakView = CollectionViewSource.GetDefaultView(TweakOptions);
        TweakView.Filter = FilterTweaks;
        DataContext = this;
        TweakCategoryList.Items.Add(AllCategories);
        foreach (var category in TweakOptions.Select(x => x.Category).Distinct().OrderBy(x => x)) TweakCategoryList.Items.Add(category);
        TweakCategoryList.SelectedIndex = 0;
        VersionText.Text = $"Versión {App.Version}";
        AboutText.Text = $"Decyber Tools {App.Version}";
        ApplySettingsToUi();
        UpdateTweakCounters();
        UpdateUninstallCounter();
        UpdateQueueStatus();
        ShowSystemSummary();
        Loaded += MainWindow_Loaded;
    }

    private const string AllCategories = "Todo";

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        App.WriteLog("Ventana cargada.");
        if (_settings.UpdateApp) _ = CheckAppUpdateAsync(false);
        StatusText.Text = "Comprobando WinGet…";
        await Task.Yield();
        try
        {
            var (found, version) = await _winget.CheckWingetAsync();
            if (!found)
            {
                // El primer arranque de WinGet tras iniciar sesión o actualizarse puede fallar una vez.
                await Task.Delay(1500);
                (found, version) = await _winget.CheckWingetAsync();
            }
            if (!found)
            {
                SetWingetStatus(false, "WinGet no encontrado");
                StatusText.Text = "WinGet no está disponible. Instala o actualiza App Installer.";
                if (Dialogs.Confirm(this, "Para instalar y actualizar programas hace falta WinGet, que viene con «Instalador de aplicación» de Microsoft. Los tweaks y las reparaciones funcionan sin él.\n\nCuando lo instales, cierra y vuelve a abrir Decyber Tools.",
                    "Falta WinGet en este equipo", "Abrir Microsoft Store"))
                    Process.Start(new ProcessStartInfo("ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1") { UseShellExecute = true })?.Dispose();
                return;
            }
            SetWingetStatus(true, $"WinGet {version}");
            StatusText.Text = "Comprobando aplicaciones del catálogo…";
            await RefreshCatalogStatusAsync();
            if (_settings.CheckUpdatesOnStartup) await RefreshUpdatesAsync();
            else StatusText.Text = "Preparado.";
        }
        catch (Exception ex)
        {
            App.WriteLog("ERROR inicio: " + ex);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR inicio: {ex}");
            SetWingetStatus(false, "WinGet no responde");
            StatusText.Text = "La aplicación arrancó, pero hubo un error al comprobar WinGet. Consulta el registro.";
        }
    }

    private void SetWingetStatus(bool ok, string text)
    {
        WingetStatusText.Text = text;
        WingetStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, ok ? "SystemFillColorSuccessBrush" : "SystemFillColorCriticalBrush");
    }

    private void ShowSystemSummary()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var build = Environment.OSVersion.Version.Build;
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var since = uptime.TotalDays >= 1 ? $"{(int)uptime.TotalDays} d {uptime.Hours} h" : $"{uptime.Hours} h {uptime.Minutes} min";
        SystemSummaryText.Text = $"{Environment.MachineName} · Windows {(build >= 22000 ? "11" : "10")} {key?.GetValue("DisplayVersion")} (compilación {build}) · encendido desde hace {since}";
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            HomeDiskText.Text = $"{drive.AvailableFreeSpace / 1e9:0} GB";
            HomeDiskCaption.Text = $"libres de {drive.TotalSize / 1e9:0} GB en {drive.Name.TrimEnd('\\')}";
        }
        catch (IOException) { HomeDiskCaption.Text = "No se pudo leer el disco"; }
    }

    // ---- Navegación ----

    private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MainTabs is not null && NavList.SelectedItem is ListBoxItem { Uid.Length: > 0 } item) MainTabs.SelectedIndex = int.Parse(item.Uid);
    }

    private void GoTo_Click(object sender, RoutedEventArgs e) => MainTabs.SelectedIndex = int.Parse(((UIElement)sender).Uid);

    private async void HomeRefresh_Click(object sender, RoutedEventArgs e)
    {
        MainTabs.SelectedIndex = 1;
        await RefreshUpdatesAsync();
    }

    /// <summary>Abre con el botón principal el menú contextual del propio botón o de la fila que lo contiene.</summary>
    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        for (DependencyObject? current = sender as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is not FrameworkElement { ContextMenu: { } menu } owner) continue;
            menu.PlacementTarget = (UIElement)sender;
            menu.DataContext = owner.DataContext;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            return;
        }
    }

    private static T? MenuItemData<T>(object sender) where T : class => (sender as FrameworkElement)?.DataContext as T;

    private void OpenLink_Click(object sender, RoutedEventArgs e) => OpenUri((string)((FrameworkElement)sender).Tag);
    private void OpenStartupSettings_Click(object sender, RoutedEventArgs e) => OpenUri("ms-settings:startupapps");
    private void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = "No se pudo abrir: " + ex.Message; }
    }

    private void ApplySettingsToUi()
    {
        _loadingSettings = true;
        SettingsTheme.SelectedIndex = _settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        SilentCheckBox.IsChecked = _settings.SilentUpdates;
        InstallSilentCheckBox.IsChecked = _settings.SilentInstalls;
        SettingsSilentUpdates.IsChecked = _settings.SilentUpdates;
        SettingsSilentInstalls.IsChecked = _settings.SilentInstalls;
        SettingsUpdateApp.IsChecked = _settings.UpdateApp;
        SettingsCheckUpdatesOnStartup.IsChecked = _settings.CheckUpdatesOnStartup;
        SettingsIncludeUnknown.IsChecked = _settings.IncludeUnknown;
        SettingsIncludePinned.IsChecked = _settings.IncludePinned;
        SettingsEnableNotifications.IsChecked = _settings.EnableNotifications;
        _loadingSettings = false;
        ApplyTheme();
        UpdateIgnoredText();
    }

#pragma warning disable WPF0001 // ThemeMode sigue marcado como experimental en .NET 10
    private void ApplyTheme() => Application.Current.ThemeMode = _settings.Theme switch { "Light" => ThemeMode.Light, "Dark" => ThemeMode.Dark, _ => ThemeMode.System };
#pragma warning restore WPF0001

    private async Task RefreshCatalogStatusAsync()
    {
        try
        {
            var installed = await _winget.GetInstalledIdsAsync(Catalog.Select(x => x.Id));
            foreach (var app in Catalog)
            {
                if (app.IsPartOfWindows) { app.Status = "Viene con Windows"; continue; }
                if (app.Website.Length > 0)
                {
                    var found = SoftwareCatalog.FindInstalledVersion(app.Name);
                    app.InstalledVersion = found ?? "";
                    app.Status = found is null ? "Web oficial" : "Instalado";
                    continue;
                }
                app.InstalledVersion = installed.GetValueOrDefault(app.Id, "");
                app.Status = installed.ContainsKey(app.Id) ? (WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado") : "No instalado";
                if (app.Status is "Instalado" or "Protegido") app.IsSelected = false;
            }
            HomeCatalogText.Text = Catalog.Count(x => !x.CanInstall).ToString();
            HomeCatalogCaption.Text = $"instaladas de {Catalog.Count} del catálogo";
            UpdateInstallCounter();
        }
        catch (Exception ex)
        {
            HomeCatalogCaption.Text = "No se pudo comprobar el catálogo";
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR catálogo: {ex}");
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshUpdatesAsync();

    private async Task RefreshUpdatesAsync()
    {
        if (_busy) return;
        SetBusy(true, "Buscando actualizaciones…");
        ProgressBar.IsIndeterminate = true;
        try
        {
            var allUpdates = await _winget.GetUpdatesAsync(_settings.IncludeUnknown, _settings.IncludePinned);
            var updates = allUpdates.Where(p =>
                !_ignoredUpdateApps.Contains(p.Id) &&
                !_ignoredUpdateVersions.Contains($"{p.Id}|{p.AvailableVersion}")).ToList();
            foreach (var old in Updates) old.PropertyChanged -= Package_PropertyChanged;
            Updates.Clear();
            foreach (var package in updates) { package.PropertyChanged += Package_PropertyChanged; Updates.Add(package); }
            _updatesChecked = true;
            StatusText.Text = Updates.Count == 0 ? "Todo está actualizado." : $"Se han encontrado {Updates.Count} actualizaciones.";
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Búsqueda: {Updates.Count} actualizaciones.");
            UpdateCounters();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Error al consultar WinGet.";
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR actualizaciones: {ex}");
            Dialogs.Info(this, ex.Message, "Decyber Tools");
        }
        finally { ProgressBar.IsIndeterminate = false; ProgressBar.Value = 0; SetBusy(false); }
    }

    private async void UpdateSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = Updates.Where(x => x.IsSelected).ToList(); if (selected.Count == 0) return;
        if (!Dialogs.Confirm(this, $"Se actualizarán {selected.Count} programas, uno por uno.", "Confirmar actualizaciones")) return;
        PrepareQueue(selected.Select(x => new OperationItem { Type = "Actualizar", Name = x.Name, Id = x.Id }));
        SetBusy(true, "Actualizando…");
        var ok = 0; var failed = 0; var done = 0; var problems = new List<string>();
        try
        {
            var started = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var downloads = StartDownloads(selected.Select(x => (x.Id, x.Name, (Action<string>)(t => x.Status = t))).ToList(), started);
            for (var i = 0; i < selected.Count; i++)
            {
                if (!await WaitForQueueAsync()) break;
                var package = selected[i];
                started.Add(package.Id);
                var operation = Operations.FirstOrDefault(o => o.Type == "Actualizar" && o.Id.Equals(package.Id, StringComparison.OrdinalIgnoreCase) && o.Status == "En espera");
                if (operation is not null) operation.Status = "Ejecutando";
                package.Status = "Actualizando…"; UpdateQueueStatus(); UpdatesGrid.ScrollIntoView(package);
                var (title, count) = ($"{i + 1} de {selected.Count} · {package.Name}", selected.Count);
                _log.AppendLine($"\n[{DateTime.Now:HH:mm:ss}] Actualizando {package.Name} ({package.Id})…");
                var result = await TrackAsync(title, count, x => package.Status = x, async p => { p = await AfterDownloadAsync(downloads, package.Id, p); return await _winget.UpgradeAsync(package, SilentCheckBox.IsChecked == true, p); });
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Actualizando {package.Name} ({package.Id})…\n{result.Output}\n");
                if (result.Success && !await ConfirmUpdatedAsync(package, title, count))
                {
                    package.Status = "Sin actualizar"; failed++;
                    if (operation is not null) operation.Status = "Sin actualizar";
                    var reason = $"Sigue en la versión {package.InstalledVersion}, aunque el instalador dice que ha terminado bien.";
                    AddHistory("Actualización", package.Name, package.Id, "Sin actualizar", reason);
                    problems.Add($"{package.Name}: {reason} Prueba a cerrarlo o a reiniciar el equipo.");
                }
                else if (result.Success)
                {
                    package.Status="Instalado"; package.IsSelected=false; ok++;
                    if(operation is not null) operation.Status="Correcto";
                    AddHistory("Actualización",package.Name,package.Id,"Correcto",$"{package.InstalledVersion} → {package.AvailableVersion}");
                }
                else if (WingetService.RequiresInstallerMigration(result.Output))
                {
                    package.Status="Requiere migración"; if(operation is not null)operation.Status="Requiere migración";
                    if(Dialogs.Confirm(this, $"{package.Name} usa ahora una tecnología de instalación diferente. Para actualizar hay que desinstalar la versión actual e instalar la nueva. Puede que tengas que volver a iniciar sesión en el programa.", "Cambiar a la versión nueva", "Desinstalar e instalar"))
                    {
                        var migration=await ReinstallWithHelpAsync(title, count, x => package.Status = x, package.Id, package.Name, SilentCheckBox.IsChecked == true);
                        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Migración {package.Name}: {migration.Output}");
                        if(migration.Success){package.Status="Instalado";package.IsSelected=false;ok++;if(operation is not null)operation.Status="Correcto";AddHistory("Migración",package.Name,package.Id,"Correcto",migration.Output);}
                        else
                        {
                            var stillInstalled=await _winget.IsInstalledAsync(package.Id);
                            package.Status = WingetService.ProprietaryUninstallerFailed(migration.Output)
                                ? "Requiere desinstalar la versión actual"
                                : (stillInstalled ? "Instalado · migración pendiente" : "Error");
                            failed++;
                            if(operation is not null) operation.Status = WingetService.ProprietaryUninstallerFailed(migration.Output) ? "Intervención manual" : "Error";
                            AddHistory("Migración",package.Name,package.Id,"Error",ShortDetails(migration.Output));
                        }
                    }
                    else { package.Status="Migración pendiente"; failed++; if(operation is not null)operation.Status="Omitido"; }
                }
                else if (WingetService.WasUacCancelled(result.Output))
                {
                    package.Status="Cancelado"; failed++; if(operation is not null)operation.Status="Cancelado";
                    AddHistory("Actualización",package.Name,package.Id,"Cancelado","Operación cancelada por el usuario.");
                }
                else if (WingetService.UpgradeFailedDuringUninstall(result.Output))
                {
                    package.Status="Requiere reparación";
                    if(operation is not null) operation.Status="Requiere reparación";

                    var retry = Dialogs.Confirm(this, 
                        $"{package.Name} no pudo retirar la versión anterior (1603).\n\n" +
                        "Podemos intentar desinstalarla con el contexto correcto y, si funciona, instalar la nueva versión.\n\n" +
                        "¿Quieres intentarlo?", "Recuperar actualización", "Intentarlo");

                    if (retry)
                    {
                        var repair = await ReinstallWithHelpAsync(title, count, x => package.Status = x, package.Id, package.Name, SilentCheckBox.IsChecked == true);
                        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Recuperación {package.Name}: {repair.Output}");

                        if (repair.Success)
                        {
                            package.Status="Instalado";
                            package.IsSelected=false;
                            ok++;
                            if(operation is not null) operation.Status="Correcto";
                            AddHistory("Recuperación",package.Name,package.Id,"Correcto",repair.Output);
                        }
                        else
                        {
                            var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                            package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                            failed++;
                            if(operation is not null) operation.Status="Error";
                            AddHistory("Recuperación",package.Name,package.Id,"Error",ShortDetails(repair.Output));
                        }
                    }
                    else
                    {
                        var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                        package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                        failed++;
                        if(operation is not null) operation.Status="Omitido";
                    }
                }
                else if (WingetService.ProprietaryUninstallerFailed(result.Output))
                {
                    var retry = Dialogs.Confirm(this, $"{package.Name} no se ha podido actualizar porque su desinstalador ha fallado.\n\n¿Desinstalamos la versión actual e instalamos la nueva? Puede que tengas que volver a iniciar sesión en el programa.", "Falta quitar la versión anterior", "Desinstalar e instalar");
                    var reinstall = retry ? await ReinstallWithHelpAsync(title, count, x => package.Status = x, package.Id, package.Name, SilentCheckBox.IsChecked == true) : (Success: false, Output: "El desinstalador del programa falló (0xFFFFFFFF).");
                    _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {package.Name}: {reinstall.Output}");
                    if (reinstall.Success) { package.Status = "Instalado"; package.IsSelected = false; ok++; }
                    else { package.Status = await _winget.IsInstalledAsync(package.Id) ? "Requiere desinstalar la versión actual" : "Error"; failed++; }
                    if (operation is not null) operation.Status = reinstall.Success ? "Correcto" : "Error";
                    AddHistory("Actualización", package.Name, package.Id, reinstall.Success ? "Correcto" : "Error", reinstall.Success ? $"{package.InstalledVersion} → {package.AvailableVersion}" : ShortDetails(reinstall.Output));
                }
                else
                {
                    var stillInstalled = await _winget.IsInstalledAsync(package.Id);
                    package.Status = stillInstalled ? "Instalado · actualización pendiente" : "Error";
                    failed++;
                    if(operation is not null) operation.Status="Error";
                    AddHistory("Actualización",package.Name,package.Id,"Error",ShortDetails(result.Output));
                    problems.Add($"{package.Name}: {ShortDetails(result.Output)}");
                }
                done++;
            }
            await downloads.DisposeAsync();
            foreach (var left in selected.Skip(done)) left.Status = "Disponible";
            StatusText.Text = BatchSummary("Actualización", ok, failed, selected.Count - done);
        }
        finally { SetBusy(false); UpdateCounters(); _installedLoaded = false; }
        ShowProblems("No se han podido actualizar", problems);
    }

    private void ShowProblems(string title, List<string> problems)
    {
        if (problems.Count > 0) Dialogs.Info(this, string.Join("\n\n", problems) + "\n\nEl detalle completo está en Actividad.", title);
    }

    /// <summary>
    /// Algunos instaladores terminan sin error y no cambian nada. Se mira la versión que ha quedado, con un margen
    /// por si siguen trabajando, y si es la misma se ofrece repetir con las ventanas del instalador a la vista.
    /// </summary>
    private async Task<bool> ConfirmUpdatedAsync(PackageUpdate package, string title, int count)
    {
        if (await ChangedAsync()) return true;
        if (!Dialogs.Confirm(this, $"El instalador de {package.Name} dice que ha terminado, pero sigue en la versión {package.InstalledVersion}.\n\nCierra el programa si lo tienes abierto. ¿Lo repetimos con las ventanas del instalador a la vista, para ver qué ocurre?", "No se ha actualizado", "Repetir con ventanas")) return false;
        var retry = await TrackAsync(title, count, x => package.Status = x, p => _winget.UpgradeAsync(package, false, p, true));
        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Repetición de {package.Name} con ventanas:\n{retry.Output}\n");
        return await ChangedAsync();

        async Task<bool> ChangedAsync()
        {
            package.Status = "Comprobando…";
            for (var i = 0; ; i++)
            {
                if (!await _winget.IsStillAtVersionAsync(package.Id, package.InstalledVersion)) return true;
                if (i == 4) return false;
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
        }
    }

    private async void InstallSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = Catalog.Where(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido")).Concat(SearchResults.Where(x => x.IsSelected && (x.Status != "Instalado" && x.Status != "Protegido"))).GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        if (selected.Count == 0) return;
        if (!Dialogs.Confirm(this, $"Se instalarán {selected.Count} aplicaciones mediante WinGet.", "Confirmar instalación")) return;
        PrepareQueue(selected.Select(x => new OperationItem { Type = "Instalar", Name = x.Name, Id = x.Id }));
        SetBusy(true, "Instalando aplicaciones…");
        var ok = 0; var failed = 0; var done = 0; var problems = new List<string>();
        try
        {
            var started = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var downloads = StartDownloads(selected.Select(x => (x.Id, x.Name, (Action<string>)(t => x.Status = t))).ToList(), started);
            for (var i = 0; i < selected.Count; i++)
            {
                if (!await WaitForQueueAsync()) break;
                var app = selected[i];
                started.Add(app.Id);
                var operation = Operations.FirstOrDefault(o => o.Type == "Instalar" && o.Id.Equals(app.Id, StringComparison.OrdinalIgnoreCase) && o.Status == "En espera");
                if (operation is not null) operation.Status = "Ejecutando";
                UpdateQueueStatus(); StatusText.Text = $"Comprobando {app.Name}…";
                if (await _winget.IsInstalledAsync(app.Id))
                {
                    app.Status = WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado"; app.IsSelected = false; ok++;
                    if (operation is not null) operation.Status = "Omitido";
                    AddHistory("Instalación", app.Name, app.Id, "Omitido", "Ya estaba instalado; no se ha reinstalado.");
                    _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {app.Name} ya estaba instalado; instalación omitida.");
                }
                else
                {
                    app.Status = "Instalando…";
                    StatusText.Text = "Instalando aplicaciones…";
                    var result = await TrackAsync($"{i + 1} de {selected.Count} · {app.Name}", selected.Count, x => app.Status = x, async p => { p = await AfterDownloadAsync(downloads, app.Id, p); return await _winget.InstallAsync(app.Id, InstallSilentCheckBox.IsChecked == true, p); }); _log.AppendLine(result.Output);
                    if (result.Success) { app.Status = "Instalado"; app.IsSelected = false; ok++; if (operation is not null) operation.Status = "Correcto"; AddHistory("Instalación", app.Name, app.Id, "Correcto", app.Version); }
                    else { app.Status = "Error"; failed++; if (operation is not null) operation.Status = "Error"; AddHistory("Instalación", app.Name, app.Id, "Error", ShortDetails(result.Output)); problems.Add($"{app.Name}: {ShortDetails(result.Output)}"); }
                }
                done++;
            }
            await downloads.DisposeAsync();
            foreach (var left in selected.Skip(done)) left.Status = "No instalado";
            StatusText.Text = BatchSummary("Instalación", ok, failed, selected.Count - done);
        }
        finally { SetBusy(false); UpdateInstallCounter(); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
        ShowProblems("No se han podido instalar", problems);
    }

    private async void RefreshCatalogButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return; SetBusy(true, "Actualizando estado del catálogo…"); ProgressBar.IsIndeterminate = true;
        try { await RefreshCatalogStatusAsync(); StatusText.Text = "Estados del catálogo actualizados."; }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private void BasicProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(BasicProfileButton, "Google.Chrome", "7zip.7zip", "VideoLAN.VLC", "voidtools.Everything", "Microsoft.PowerToys");
    private void TechProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(TechProfileButton, "7zip.7zip", "Notepad++.Notepad++", "Microsoft.PowerToys", "Git.Git", "Microsoft.VisualStudioCode", "PuTTY.PuTTY", "WinSCP.WinSCP", "Rufus.Rufus", "Ventoy.Ventoy");
    private void NetworkProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(NetworkProfileButton, "PuTTY.PuTTY", "WinSCP.WinSCP", "WiresharkFoundation.Wireshark", "Insecure.Nmap", "Famatech.AdvancedIPScanner", "leeter.WinMTR");
    private void MediaProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(MediaProfileButton, "VideoLAN.VLC", "OBSProject.OBSStudio", "Spotify.Spotify", "Discord.Discord", "Telegram.TelegramDesktop", "Audacity.Audacity", "HandBrake.HandBrake", "GIMP.GIMP.3");
    private void SecurityProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(SecurityProfileButton, ["Malwarebytes.Malwarebytes", "DominikReichl.KeePass", "Bitwarden.Bitwarden", .. SoftwareCatalog.Firewalls]);
    private void ProtonProfileButton_Click(object sender, RoutedEventArgs e) => ApplyProfile(ProtonProfileButton, "Proton.ProtonMail", "Proton.ProtonVPN", "Proton.ProtonPass", "Proton.ProtonAuthenticator", "Proton.ProtonDrive", "Proton.ProtonMeet");
    private void ClearProfileButton_Click(object sender, RoutedEventArgs e) { foreach (var item in Catalog) item.IsSelected = false; foreach (var item in SearchResults) item.IsSelected = false; StatusText.Text = "Selección vaciada."; UpdateInstallCounter(); }
    private void AllPacksButton_Click(object sender, RoutedEventArgs e) => ShowPack(AllPacksButton, null);

    /// <summary>Muestra solo los programas del pack y marca los que faltan. Pulsar el pack activo vuelve al catálogo completo.</summary>
    private void ApplyProfile(ToggleButton button, params string[] ids)
    {
        if (button.IsChecked != true) { ShowPack(AllPacksButton, null); return; }
        if (SearchResults.Count > 0) { SearchResults.Clear(); SearchResultsPanel.Visibility = Visibility.Collapsed; }
        CatalogFilterTextBox.Clear();
        CategoryComboBox.SelectedIndex = 0;
        var wanted = ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Catalog) item.IsSelected = item.CanInstall && wanted.Contains(item.Id) && !SoftwareCatalog.Firewalls.Contains(item.Id);
        ShowPack(button, wanted);
        var installed = Catalog.Count(x => wanted.Contains(x.Id) && !x.CanInstall);
        StatusText.Text = $"{button.Content}: {Plural(wanted.Count, "programa", "programas")}, {Plural(installed, "ya instalado", "ya instalados")}, {Plural(Catalog.Count(x => x.IsSelected), "seleccionado", "seleccionados")}."
            + (wanted.Overlaps(SoftwareCatalog.Firewalls) ? " Si quieres un cortafuegos, elige solo uno." : "");
        UpdateInstallCounter();
    }

    private void ShowPack(ToggleButton active, HashSet<string>? ids)
    {
        _pack = ids;
        foreach (var button in new[] { AllPacksButton, BasicProfileButton, TechProfileButton, NetworkProfileButton, MediaProfileButton, SecurityProfileButton, ProtonProfileButton }) button.IsChecked = button == active;
        CatalogView.Refresh();
    }


    private async void WingetSearchButton_Click(object sender, RoutedEventArgs e) => await SearchWingetAsync();
    private async void CatalogFilterTextBox_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await SearchWingetAsync(); } }
    private async Task SearchWingetAsync()
    {
        if (_busy) return; var query = CatalogFilterTextBox.Text.Trim(); if (query.Length < 2) { StatusText.Text = "Escribe al menos 2 caracteres para buscar en WinGet."; return; }
        SetBusy(true, $"Buscando '{query}' en WinGet…"); ProgressBar.IsIndeterminate = true;
        try
        {
            SearchResults.Clear(); var results = await _winget.SearchAsync(query); var installed = await _winget.GetInstalledIdsAsync(results.Select(x => x.Id));
            foreach (var item in results) { item.InstalledVersion = installed.GetValueOrDefault(item.Id, ""); item.Status = installed.ContainsKey(item.Id) ? (WingetService.IsProtectedPackage(item.Id) ? "Protegido" : "Instalado") : "Disponible"; item.PropertyChanged += SoftwareItem_PropertyChanged; SearchResults.Add(item); }
            SearchResultsPanel.Visibility = Visibility.Visible;
            SearchResultsTitle.Text = SearchResults.Count == 0 ? $"WinGet no tiene resultados para «{query}»" : $"{SearchResults.Count} resultados en WinGet para «{query}»";
            StatusText.Text = $"{SearchResults.Count} resultados para '{query}'.";
        }
        catch (Exception ex) { _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR búsqueda: {ex}"); Dialogs.Info(this, ex.Message, "Búsqueda WinGet"); }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); UpdateInstallCounter(); }
    }

    private void CloseSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchResults.Clear();
        SearchResultsPanel.Visibility = Visibility.Collapsed;
        CatalogFilterTextBox.Clear();
        UpdateInstallCounter();
    }

    private async Task RefreshInstalledAsync()
    {
        if (_busy) return; SetBusy(true, "Leyendo aplicaciones instaladas…"); ProgressBar.IsIndeterminate = true;
        try
        {
            foreach (var old in InstalledPackages) old.PropertyChanged -= InstalledPackage_PropertyChanged;
            InstalledPackages.Clear();
            foreach (var app in await _winget.GetInstalledPackagesAsync()) { app.Status = WingetService.IsProtectedPackage(app.Id) ? "Protegido" : "Instalado"; app.PropertyChanged += InstalledPackage_PropertyChanged; InstalledPackages.Add(app); }
            AppIcons.Forget();
            _installedLoaded = true; InstalledCountText.Text = $"{InstalledPackages.Count} aplicaciones detectadas por WinGet."; InstalledView.Refresh(); StatusText.Text = "Lista de aplicaciones instaladas actualizada."; UpdateUninstallCounter();
        }
        catch (Exception ex) { _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR instaladas: {ex}"); Dialogs.Info(this, ex.Message, "Aplicaciones instaladas"); }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void RefreshInstalledButton_Click(object sender, RoutedEventArgs e) => await RefreshInstalledAsync();

    private async void UninstallSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var selected = InstalledPackages.Where(x => x.IsSelected).ToList(); if (selected.Count == 0) return;
        var names = string.Join("\n", selected.Take(12).Select(x => x.Name)) + (selected.Count > 12 ? $"\ny {selected.Count - 12} más" : "");
        var warning = names + "\n\nEsto puede eliminar sus datos y su configuración." + (selected.Any(x => x.Level.Length > 0) ? " Las que vienen con Windows se pueden recuperar desde Microsoft Store; las retiradas, no siempre." : "");
        if (!Dialogs.Confirm(this, warning, selected.Count == 1 ? "¿Desinstalar 1 aplicación?" : $"¿Desinstalar {selected.Count} aplicaciones?", "Desinstalar")) return;
        PrepareQueue([]);
        SetBusy(true, "Desinstalando…");
        var removed = 0; var notRemoved = new List<string>();
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                if (!await WaitForQueueAsync()) break;
                var app = selected[i];
                if (WingetService.IsProtectedPackage(app.Id))
                {
                    _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {app.Name}: componente protegido; desinstalación omitida.");
                    AddHistory("Desinstalación", app.Name, app.Id, "Omitido", "Componente protegido de Windows");
                    app.IsSelected = false; continue;
                }
                var result = await UninstallWithHelpAsync($"{i + 1} de {selected.Count} · {app.Name}", selected.Count, x => app.Status = x, app.Id, app.Name, app.Source); if (result.Success) removed++; else notRemoved.Add(app.Name); _log.AppendLine(result.Output);
                var stillInstalled = !result.Success && await _winget.IsInstalledAsync(app.Id);
                AddHistory("Desinstalación", app.Name, app.Id, result.Success ? "Correcto" : "Error", result.Success ? app.Version : ShortDetails(result.Output) + (stillInstalled ? " · Sigue instalado" : ""));
            }
            _installedLoaded = false;
        }
        finally { SetBusy(false); }
        await RefreshInstalledAsync();
        await RefreshCatalogStatusAsync();
        StatusText.Text = $"{Plural(removed, "programa desinstalado", "programas desinstalados")}." + (notRemoved.Count > 0 ? $" Siguen instalados: {string.Join(", ", notRemoved)}." : "");
    }

    private void SoftwareTile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: SoftwareItem { Website.Length: > 0 } item } box) return;
        box.GetBindingExpression(ToggleButton.IsCheckedProperty)?.UpdateTarget();
        OpenWebsite(item);
    }

    private void OpenWebsite(SoftwareItem item)
    {
        if (item.IsPartOfWindows)
        {
            Process.Start(new ProcessStartInfo(item.Website) { UseShellExecute = true })?.Dispose();
            StatusText.Text = "Abriendo Firewall y protección de red en Seguridad de Windows.";
            return;
        }
        if (!Dialogs.Confirm(this, $"{item.Name} no está en WinGet, así que no se puede instalar desde aquí. Puedes descargarlo de la web de su autor:\n\n{item.Id}", "Descargar de la web oficial", "Abrir la web")) return;
        Process.Start(new ProcessStartInfo(item.Website) { UseShellExecute = true })?.Dispose();
        StatusText.Text = $"Web de {item.Name} abierta en el navegador.";
    }

    private async void ContextInstall_Click(object sender, RoutedEventArgs e)
    {
        var item = MenuItemData<SoftwareItem>(sender);
        if (item is null || _busy) return;
        if (item.Website.Length > 0) { OpenWebsite(item); return; }
        if (await _winget.IsInstalledAsync(item.Id))
        {
            item.Status = WingetService.IsProtectedPackage(item.Id) ? "Protegido" : "Instalado";
            item.IsSelected = false;
            StatusText.Text = $"{item.Name} ya está instalado.";
            return;
        }
        if (!Dialogs.Confirm(this, $"¿Instalar {item.Name} mediante WinGet?", "Instalar aplicación")) return;
        SetBusy(true, $"Instalando {item.Name}…"); ProgressBar.IsIndeterminate = true;
        var problems = new List<string>();
        try
        {
            item.Status = "Instalando…";
            await using var downloads = StartDownloads([(item.Id, item.Name, _ => { })], [item.Id]);
            var result = await TrackAsync(item.Name, 1, x => item.Status = x, async p => { p = await AfterDownloadAsync(downloads, item.Id, p); return await _winget.InstallAsync(item.Id, InstallSilentCheckBox.IsChecked == true, p); });
            _log.AppendLine(result.Output);
            item.Status = result.Success ? "Instalado" : "Error";
            if (!result.Success) problems.Add($"{item.Name}: {ShortDetails(result.Output)}");
            AddHistory("Instalación", item.Name, item.Id, result.Success ? "Correcto" : "Error", result.Success ? item.Version : ShortDetails(result.Output));
            StatusText.Text = result.Success ? $"{item.Name} instalado correctamente." : $"Error al instalar {item.Name}.";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
        ShowProblems("No se ha podido instalar", problems);
    }

    private async void ContextUninstall_Click(object sender, RoutedEventArgs e)
    {
        var item = MenuItemData<SoftwareItem>(sender);
        if (item is null || _busy) return;
        if (item.Website.Length > 0) { StatusText.Text = item.IsPartOfWindows ? "El firewall forma parte de Windows y no se desinstala." : $"{item.Name} se desinstala desde la sección Instaladas."; return; }
        if (!await _winget.IsInstalledAsync(item.Id))
        {
            item.Status = "No instalado";
            StatusText.Text = $"{item.Name} no está instalado.";
            return;
        }
        if (WingetService.IsProtectedPackage(item.Id))
        {
            item.Status = "Protegido";
            Dialogs.Info(this, $"{item.Name} es un componente protegido de Windows y no se desinstalará desde esta aplicación.", "Componente protegido");
            StatusText.Text = $"{item.Name}: componente protegido.";
            return;
        }
        if (!Dialogs.Confirm(this, $"¿Desinstalar {item.Name}?\n\nWindows solicitará permisos de administrador si son necesarios.", "Desinstalar aplicación")) return;
        SetBusy(true, $"Desinstalando {item.Name}…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var result = await UninstallWithHelpAsync(item.Name, 1, x => item.Status = x, item.Id, item.Name);
            _log.AppendLine(result.Output);
            AddHistory("Desinstalación", item.Name, item.Id, result.Success ? "Correcto" : "Error", result.Success ? "Desde menú contextual" : ShortDetails(result.Output));
            var stillInstalled = !result.Success && await _winget.IsInstalledAsync(item.Id);
            item.Status = result.Success ? "No instalado" : (stillInstalled ? "Instalado" : item.Status);
            StatusText.Text = result.Success ? $"{item.Name} desinstalado correctamente." : $"No se pudo desinstalar {item.Name}. {(stillInstalled ? "La aplicación sigue instalada." : "")}";
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); await RefreshCatalogStatusAsync(); _installedLoaded = false; }
    }

    private async void UpdateDetails_Click(object sender, RoutedEventArgs e)
    {
        var item = MenuItemData<PackageUpdate>(sender);
        if (item is null) return;
        var details = await _winget.ShowPackageAsync(item.Id);
        Dialogs.ShowText(this, details, item.Name);
    }

    private void IgnoreUpdateVersion_Click(object sender, RoutedEventArgs e)
    {
        var item = MenuItemData<PackageUpdate>(sender);
        if (item is null) return;
        _ignoredUpdateVersions.Add($"{item.Id}|{item.AvailableVersion}");
        _storage.SaveIgnoredUpdateVersions(_ignoredUpdateVersions);
        Updates.Remove(item);
        UpdateIgnoredText(); UpdateCounters();
        StatusText.Text = $"Se ignorará {item.Name} {item.AvailableVersion}. Futuras versiones volverán a aparecer.";
    }

    private void IgnoreUpdateApp_Click(object sender, RoutedEventArgs e)
    {
        var item = MenuItemData<PackageUpdate>(sender);
        if (item is null) return;
        _ignoredUpdateApps.Add(item.Id);
        _storage.SaveIgnoredUpdateApps(_ignoredUpdateApps);
        Updates.Remove(item);
        UpdateIgnoredText(); UpdateCounters();
        StatusText.Text = $"Se ignorarán las actualizaciones de {item.Name}.";
    }

    private void ClearIgnoredUpdates_Click(object sender, RoutedEventArgs e)
    {
        _ignoredUpdateApps.Clear(); _ignoredUpdateVersions.Clear();
        _storage.SaveIgnoredUpdateApps(_ignoredUpdateApps);
        _storage.SaveIgnoredUpdateVersions(_ignoredUpdateVersions);
        UpdateIgnoredText();
        StatusText.Text = "Lista de actualizaciones ignoradas borrada.";
    }

    private void UpdateIgnoredText()
    {
        if (IgnoredUpdatesText is null) return;
        IgnoredUpdatesText.Text = $"{_ignoredUpdateApps.Count} aplicaciones · {_ignoredUpdateVersions.Count} versiones ignoradas";
    }

    private void PrepareQueue(IEnumerable<OperationItem> items)
    {
        foreach (var old in Operations.Where(o => o.Status == "En espera").ToList()) old.Status = "Cancelado";
        foreach (var item in items) Operations.Add(item);
        _queueCancelled = false;
        _queuePaused = false;
        if (PauseQueueButton is not null) PauseQueueButton.Content = "Pausar";
        UpdateQueueStatus();
    }

    private async Task<bool> WaitForQueueAsync()
    {
        while (_queuePaused && !_queueCancelled)
        {
            UpdateQueueStatus();
            OperationDetail.Text = "En pausa";
            await Task.Delay(200);
        }
        if (_queueCancelled)
        {
            foreach (var op in Operations.Where(o => o.Status == "En espera")) op.Status = "Cancelado";
            UpdateQueueStatus();
            return false;
        }
        return true;
    }

    private void PauseQueueButton_Click(object sender, RoutedEventArgs e)
    {
        _queuePaused = !_queuePaused;
        PauseQueueButton.Content = _queuePaused ? "Reanudar" : "Pausar";
        UpdateQueueStatus();
    }

    /// <summary>Deja terminar el programa actual y no empieza el siguiente. Se puede deshacer mientras tanto.</summary>
    private void StopQueueButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy) return;
        _queueCancelled = !_queueCancelled;
        UpdateQueueStatus();
        StatusText.Text = _queueCancelled ? "Se parará cuando termine el programa actual." : "Se continuará con el resto.";
    }

    private static string BatchSummary(string action, int ok, int failed, int left) =>
        $"{action} {(left > 0 ? "detenida" : "terminada")}: {Plural(ok, "correcta", "correctas")}"
        + (failed > 0 ? $", {failed} con error" : "") + (left > 0 ? $", {left} sin hacer" : "") + ".";

    /// <summary>Ejecuta una operación de WinGet mostrando su fase, avance y tiempo en el panel inferior.</summary>
    private async Task<(bool Success, string Output)> TrackAsync(string title, int count, Action<string> setStatus, Func<IProgress<WingetProgress>, Task<(bool Success, string Output)>> run)
    {
        var total = Stopwatch.StartNew();
        var still = Stopwatch.StartNew();
        var current = new WingetProgress("Preparando");
        var finished = false;

        void Show()
        {
            OperationBar.IsIndeterminate = current.Percent is null;
            OperationBar.Value = current.Percent ?? 0;
            OperationDetail.Text = string.Join(" · ", new[] { current.Phase, current.Percent is { } p ? $"{p:0} %" : "", current.Amount, Elapsed(total.Elapsed) }.Where(x => x.Length > 0));
            var stuck = still.Elapsed >= StallWarning;
            OperationWarning.Visibility = stuck ? Visibility.Visible : Visibility.Collapsed;
            if (stuck) OperationWarning.Text = current.Phase == WingetProgressReader.Downloading
                ? "No hay señales de avance desde hace un rato. Puede ser una descarga lenta; comprueba también la conexión."
                : "Está tardando. Puede ser normal en programas grandes, pero mira si hay una ventana del instalador o un permiso de administrador esperando detrás.";
        }

        var progress = new Progress<WingetProgress>(value =>
        {
            if (finished) return;
            current = value;
            still.Restart();
            setStatus(value.Percent is { } p ? $"{value.Phase} {p:0} %" : value.Phase + "…");
            Show();
        });
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Show();

        OperationTitle.Text = title;
        StopQueueButton.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        OperationPanel.Visibility = Visibility.Visible;
        ProgressBar.Visibility = Visibility.Hidden;
        UpdateQueueStatus();
        Show();
        timer.Start();
        try { return await run(progress); }
        finally { finished = true; timer.Stop(); OperationWarning.Visibility = Visibility.Collapsed; OperationBar.IsIndeterminate = false; OperationBar.Value = 0; }
    }

    /// <summary>Va descargando por orden los instaladores de la lista; los de <paramref name="started"/> ya no cambian su estado desde aquí.</summary>
    private InstallerPrefetcher StartDownloads(List<(string Id, string Name, Action<string> SetStatus)> items, HashSet<string> started)
    {
        var ready = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var report = new Progress<(string Id, WingetProgress? Value)>(r =>
        {
            if (!_busy) return;
            if (r.Value?.Phase == InstallerPrefetcher.Ready) ready.Add(r.Id);
            var waiting = ready.Count(x => !started.Contains(x));
            var active = "";
            if (!started.Contains(r.Id))
            {
                var item = items.First(x => x.Id.Equals(r.Id, StringComparison.OrdinalIgnoreCase));
                item.SetStatus(r.Value is null ? "Disponible" : r.Value.Percent is { } p ? $"{r.Value.Phase} {p:0} %" : r.Value.Phase == InstallerPrefetcher.Ready ? r.Value.Phase : r.Value.Phase + "…");
                if (r.Value is { } v && v.Phase != InstallerPrefetcher.Ready)
                    active = string.Join(" · ", new[] { $"descargando {item.Name}", v.Percent is { } q ? $"{q:0} %" : "", v.Amount }.Where(x => x.Length > 0));
            }
            OperationNext.Text = "Mientras tanto: " + string.Join(" · ", new[] { active, waiting > 0 ? Plural(waiting, "lista para instalar", "listas para instalar") : "" }.Where(x => x.Length > 0));
            OperationNext.Visibility = active.Length > 0 || waiting > 0 ? Visibility.Visible : Visibility.Collapsed;
        });
        return new InstallerPrefetcher(items.Select(x => x.Id).ToList(), _winget.GetInstallerAsync, () => _queueCancelled || _queuePaused, report);
    }

    /// <summary>Espera el instalador adelantado. Si está listo, WinGet pasa directamente a instalar.</summary>
    private static async Task<IProgress<WingetProgress>> AfterDownloadAsync(InstallerPrefetcher downloads, string id, IProgress<WingetProgress> progress) =>
        await downloads.WaitAsync(id, progress)
            ? new RelayProgress(v => progress.Report(v.Phase == WingetProgressReader.Preparing ? v with { Phase = WingetProgressReader.Installing } : v))
            : progress;

    private static readonly TimeSpan StallWarning = TimeSpan.FromSeconds(90);
    private static string Elapsed(TimeSpan t) => t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes} min {t.Seconds:00} s" : $"{t.Seconds} s";

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!e.Cancel && OperationPanel.Visibility == Visibility.Visible && !Dialogs.Confirm(this,
            "Hay un programa a medio instalar o desinstalar. Si cierras ahora no se hará el resto, y el actual puede quedar incompleto.\n\nPara parar sin riesgo, usa «Parar después de esta».",
            "¿Cerrar Decyber Tools?", "Cerrar igualmente")) e.Cancel = true;
        base.OnClosing(e);
    }

    private void ClearQueueButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var op in Operations.Where(o => o.Status != "Ejecutando" && o.Status != "En espera").ToList()) Operations.Remove(op);
        UpdateQueueStatus();
    }

    private void UpdateQueueStatus()
    {
        if (QueueStatusText is null) return;
        QueuePanel.Visibility = Operations.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        StopQueueButton.Content = CancelQueueButton.Content = _queueCancelled ? "Continuar con el resto" : "Parar después de esta";
        CancelQueueButton.IsEnabled = PauseQueueButton.IsEnabled = _busy;
        var waiting = Operations.Count(o => o.Status == "En espera");
        var running = Operations.Count(o => o.Status == "Ejecutando");
        QueueStatusText.Text = _queueCancelled && running > 0 ? $"Se parará al terminar el actual · {waiting} sin hacer" : _queuePaused ? $"Pausada · {waiting} pendientes" : running > 0 ? $"{running} ejecutando · {waiting} pendientes" : waiting > 0 ? $"{waiting} pendientes" : "Sin operaciones pendientes";
    }

    private void InstalledFilterTextBox_TextChanged(object sender, TextChangedEventArgs e) => InstalledView?.Refresh();
    private bool FilterInstalled(object obj)
    {
        if (obj is not InstalledPackage item) return false; var text = InstalledFilterTextBox?.Text?.Trim() ?? "";
        var kind = InstalledKindComboBox?.SelectedIndex ?? 0;
        if (kind == 1 && item.Level.Length == 0 || kind == 2 && item.Level != WindowsApps.Expendable) return false;
        return text.Length == 0 || item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Id.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private void InstalledKind_SelectionChanged(object sender, SelectionChangedEventArgs e) => InstalledView?.Refresh();

    private async void MainTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != MainTabs) return; // los desplegables y listas interiores también emiten este evento
        NavList.SelectedItem = NavList.Items.OfType<ListBoxItem>().FirstOrDefault(x => x.Uid == MainTabs.SelectedIndex.ToString());
        if (!IsLoaded || MainTabs.SelectedIndex != 3 || _installedLoaded) return;
        if (_busy) { _installedWaiting = true; return; } // al arrancar se buscan actualizaciones: se carga al terminar
        await RefreshInstalledAsync();
    }

    private void AddHistory(string action, string name, string id, string result, string details)
    {
        History.Insert(0, new HistoryEntry { Date = DateTime.Now, Action = action, Name = name, Id = id, Result = result, Details = details });
        _storage.SaveHistory(History);
    }

    private static string ShortDetails(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Sin detalles";
        var line = value.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "Error";
        return line.Length > 240 ? line[..240] + "…" : line;
    }


    private bool FilterTweaks(object item)
    {
        if (item is not TweakOption tweak) return false;
        var category = TweakCategoryList?.SelectedItem?.ToString() ?? AllCategories;
        var search = TweakSearchTextBox?.Text?.Trim() ?? "";
        if (category != AllCategories && !tweak.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) return false;
        var risk = TweakRiskComboBox?.SelectedIndex > 0 ? ((ComboBoxItem)TweakRiskComboBox.SelectedItem).Content.ToString()! : "";
        var status = TweakStatusComboBox?.SelectedIndex > 0 ? ((ComboBoxItem)TweakStatusComboBox.SelectedItem).Content.ToString()! : "";
        if (risk.Length > 0 && !tweak.Risk.Equals(risk, StringComparison.OrdinalIgnoreCase)) return false;
        if (status.Length > 0 && !tweak.Status.Equals(status, StringComparison.OrdinalIgnoreCase)) return false;
        if (TweakFavoritesOnlyCheckBox?.IsChecked == true && !tweak.IsFavorite) return false;
        return search.Length == 0 || tweak.Name.Contains(search, StringComparison.OrdinalIgnoreCase) || tweak.Description.Contains(search, StringComparison.OrdinalIgnoreCase) || tweak.Id.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshTweaksUi()
    {
        _tweaks.Refresh(TweakOptions);
        UpdateTweakCounters();
        RefreshTweakView();
    }

    private void UpdateTweakCounters()
    {
        var applied = TweakOptions.Count(x => x.IsApplied);
        TweakSummaryText.Text = $"{applied} activados de {TweakOptions.Count}. Los cambios no se aplican hasta que los confirmes.";
        HomeTweaksText.Text = applied.ToString();
        HomeTweaksCaption.Text = $"tweaks activados de {TweakOptions.Count}";
        var pending = TweakOptions.Where(x => x.IsSelected).ToList();
        TweakPendingBar.Visibility = pending.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var off = pending.Count(x => x.IsApplied);
        TweakPendingText.Text = pending.Count == 1 ? "1 cambio sin aplicar" : $"{pending.Count} cambios sin aplicar";
        if (off > 0) TweakPendingText.Text += $" ({off} para restaurar)";
    }

    private void RefreshTweakView()
    {
        if (TweakView is null) return;
        TweakView.Refresh();
        TweaksEmpty.Visibility = TweakView.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TweakSearchTextBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshTweakView();
    private void TweakFilter_Changed(object sender, RoutedEventArgs e) => RefreshTweakView();
    private void TweakFilter_SelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshTweakView();

    private void TweakOption_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TweakOption.IsSelected)) UpdateTweakCounters();
        if (e.PropertyName != nameof(TweakOption.IsFavorite)) return;
        _storage.SaveTweakFavorites(TweakOptions.Where(x => x.IsFavorite).Select(x => x.Id));
        if (TweakFavoritesOnlyCheckBox.IsChecked == true) RefreshTweakView();
    }

    private void TweakDetails_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TweakOption tweak }) Dialogs.ShowText(this, _tweaks.Describe(tweak.Id), tweak.Name);
    }

    private void TweakExportButton_Click(object sender, RoutedEventArgs e)
    {
        var ids = TweakOptions.Where(x => x.IsOn).Select(x => x.Id).ToList();
        if (ids.Count == 0) { StatusText.Text = "No hay ningún tweak activado que exportar."; return; }
        var dlg = new SaveFileDialog { Filter = "Perfil Decyber Tools (*.json)|*.json", FileName = "perfil-tweaks.json" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(ids, new JsonSerializerOptions { WriteIndented = true }));
        StatusText.Text = $"Perfil exportado: {ids.Count} tweaks.";
    }

    private void TweakImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Perfil Decyber Tools (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var ids = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(dlg.FileName)) ?? [];
            var set = ids.Select(_tweaks.Canonical).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var t in TweakOptions) t.IsSelected = t.CanToggle && !t.IsApplied && set.Contains(t.Id);
            StatusText.Text = $"Perfil importado: {TweakOptions.Count(x => x.IsSelected)} tweaks por aplicar.";
        }
        catch (Exception ex)
        {
            Dialogs.Info(this, "No se pudo importar el perfil.\n\n" + ex.Message, "Importar perfil");
        }
    }
    private void TweakRefreshButton_Click(object sender, RoutedEventArgs e) { RefreshTweaksUi(); StatusText.Text = "Estado de tweaks actualizado."; }

    private void TweakRecommendedButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var t in TweakOptions) t.IsSelected = t.Risk == "Recomendado" && !t.IsApplied && t.CanToggle;
        StatusText.Text = $"Perfil preparado: {TweakOptions.Count(x => x.IsSelected)} cambios por aplicar.";
    }
    private void TweakMinimalButton_Click(object sender, RoutedEventArgs e)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "privacy-tailored", "privacy-adid", "privacy-apptrack", "ads-silent", "ads-general", "explorer-extensions", "explorer-thispc", "taskbar-endtask" };
        foreach (var t in TweakOptions) t.IsSelected = ids.Contains(t.Id) && !t.IsApplied && t.CanToggle;
        StatusText.Text = $"Perfil preparado: {TweakOptions.Count(x => x.IsSelected)} cambios por aplicar.";
    }
    private void TweakAdvancedButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var t in TweakOptions) t.IsSelected = t.Risk != "Avanzado" && !t.IsApplied && t.CanToggle;
        StatusText.Text = $"Perfil preparado: {TweakOptions.Count(x => x.IsSelected)} cambios por aplicar.";
    }
    private void TweakClearButton_Click(object sender, RoutedEventArgs e) { foreach (var t in TweakOptions) t.IsSelected = false; StatusText.Text = "Cambios descartados."; }

    private async void TweakApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var apply = TweakOptions.Where(x => x.IsSelected && !x.IsApplied).ToList();
        var restore = TweakOptions.Where(x => x.IsSelected && x.IsApplied).ToList();
        if (apply.Count + restore.Count == 0) return;

        var lines = apply.Select(x => "Activar: " + x.Name).Concat(restore.Select(x => (x.CanRestore ? "Restaurar: " : "Desactivar: ") + x.Name)).ToList();
        var message = string.Join("\n", lines.Take(12)) + (lines.Count > 12 ? $"\ny {lines.Count - 12} más" : "");
        if (restore.Any(x => !x.CanRestore)) message += "\n\nLos que ya estaban activados antes de usar Decyber Tools no tienen copia: se pone el valor normal de Windows.";
        if (apply.Any(x => x.Risk == "Avanzado")) message += "\n\nHay ajustes avanzados: conviene crear antes un punto de restauración.";
        if (apply.Concat(restore).Any(x => x.RequiresAdmin)) message += "\n\nWindows pedirá permiso de administrador una sola vez.";
        if (!Dialogs.Confirm(this, message, lines.Count == 1 ? "¿Aplicar 1 cambio?" : $"¿Aplicar {lines.Count} cambios?", "Aplicar")) return;

        var restart = apply.Concat(restore).Any(x => x.RequiresRestart);
        var explorer = false;
        SetBusy(true, "Aplicando cambios…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _tweaks.ChangeAsync(apply, restore);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Tweaks: {r.Ok} correctos, {r.Failed} con error. {r.Details}");
            AddHistory("Tweaks", "Ajustes de Windows", "tweaks", r.Failed == 0 ? "Correcto" : r.Ok == 0 ? "Error" : "Parcial", $"{apply.Count} por activar y {restore.Count} por restaurar: {r.Ok} correctos, {r.Failed} con error");
            UpdateTweakCounters();
            RefreshTweakView();
            StatusText.Text = $"{r.Ok} cambios aplicados." + (restart && r.Ok > 0 ? " Reinicia Windows para completarlos." : "");
            if (r.Failed > 0) Dialogs.Info(this, r.Details, r.Failed == 1 ? "1 cambio no se ha podido aplicar" : $"{r.Failed} cambios no se han podido aplicar");
            explorer = r.Ok > 0 && apply.Concat(restore).Any(_tweaks.NeedsExplorerRestart);
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
        if (explorer && Dialogs.Confirm(this, "Algunos cambios no se ven hasta reiniciar el Explorador. Se cerrarán sus ventanas y la barra de tareas desaparecerá unos segundos.", "¿Reiniciar el Explorador ahora?", "Reiniciar"))
            StatusText.Text = (await _improvements.RestartExplorerAsync()).Message;
    }

    private async void CreateRestorePointButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var protection = TweakService.GetRestoreProtection();
        if (protection == TweakService.RestoreProtection.BlockedByPolicy)
        {
            Dialogs.Info(this, "Una directiva de este equipo impide usar los puntos de restauración.", "Punto de restauración");
            return;
        }
        var enable = protection == TweakService.RestoreProtection.Off;
        if (enable && !Dialogs.Confirm(this, "Windows no puede crear puntos de restauración mientras esté desactivada. Al activarla en la unidad del sistema, reservará parte del disco para guardarlos.\n\nWindows pedirá permiso de administrador.",
            "La Protección del sistema está desactivada", "Activar y crear")) return;
        SetBusy(true, "Creando punto de restauración…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _tweaks.CreateRestorePointAsync(enable);
            StatusText.Text = r.Message;
            if (!r.Success) Dialogs.Info(this, r.Message, "Punto de restauración");
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private async void RepairRunButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button b || b.Tag is not string id) return;
        var action = RepairActions.FirstOrDefault(x => x.Id == id); if (action is null) return;
        if (!Dialogs.Confirm(this, $"Ejecutar: {action.Name}?\n\n{action.Description}", "Herramientas de reparación")) return;
        SetBusy(true, action.Name + "…"); ProgressBar.IsIndeterminate = true;
        try
        {
            var r = await _repairs.RunAsync(id);
            AddHistory("Reparación", action.Name, id, r.Success ? "Correcto" : "Error", r.Message);
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] Reparación {action.Name}: {r.Message}");
            StatusText.Text = r.Message;
        }
        finally { ProgressBar.IsIndeterminate = false; SetBusy(false); }
    }

    private void BuildWindowsOptimizations()
    {
        WindowsOptimizations.Clear();
        WindowsOptimizations.Add(new(){Id="classic-menu",IsReversible=true,Category="Explorador",Name="Menú contextual completo",Description="Muestra directamente el menú contextual clásico/completo al pulsar el botón derecho, evitando 'Mostrar más opciones'.",Recommended="Clásico (preferencia)",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="trim",ActionLabel="Activar",Category="SSD / NVMe",Name="TRIM para SSD/NVMe",Description="Permite a Windows informar al SSD de bloques que ya no contienen datos útiles.",Recommended="Activado",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="power",ActionLabel="Usar Equilibrado",Category="CPU / Energía",Name="Plan de energía",Description="Controla el equilibrio entre consumo, temperatura y rendimiento del procesador.",Recommended="Equilibrado",Risk="Seguro"});
        WindowsOptimizations.Add(new(){Id="startup",ActionLabel="Abrir",Category="Inicio",Name="Programas de inicio",Description="Muestra los programas configurados para arrancar automáticamente con Windows.",Recommended="Revisar",Risk="Seguro"});
        _ = AnalyzeWindowsOptimizationsAsync();
    }

    private async Task AnalyzeWindowsOptimizationsAsync()
    {
        foreach(var item in WindowsOptimizations)
        {
            try
            {
                if(item.Id=="classic-menu")
                {
                    item.Current=_improvements.IsClassicContextMenu()?"Clásico":"Moderno";
                    item.Status=item.Current=="Clásico"?"Aplicado":"Opcional";
                }
                else if(item.Id=="trim")
                {
                    var raw=await _improvements.AnalyzeStorageAsync();
                    item.Current=raw.Contains("DisableDeleteNotify = 0",StringComparison.OrdinalIgnoreCase)?"Activado":"Revisar";
                    item.Status=item.Current=="Activado"?"Correcto":"Cambio disponible";
                }
                else if(item.Id=="power")
                {
                    var raw=await _improvements.AnalyzePowerAsync();
                    var line=raw.Replace("\r","").Split('\n').FirstOrDefault(l=>l.Contains("GUID",StringComparison.OrdinalIgnoreCase)||l.Contains("Esquema",StringComparison.OrdinalIgnoreCase));
                    var name=System.Text.RegularExpressions.Regex.Match(line??"",@"\(([^()]+)\)\s*\*?\s*$");
                    item.Current=name.Success?name.Groups[1].Value:"Detectado";
                    item.Status=item.Current.Contains("Equilibr",StringComparison.OrdinalIgnoreCase)||item.Current.Contains("Balanced",StringComparison.OrdinalIgnoreCase)?"Correcto":"Opcional";
                }
                else if(item.Id=="startup")
                {
                    var raw=await _improvements.AnalyzeStartupAsync();
                    var count=raw.Replace("\r","").Split('\n').Count(l=>l.Length>0&&!l.StartsWith(' '));
                    item.Current=Plural(count,"programa","programas");
                    item.Status="Informativo";
                }
            }
            catch(Exception ex){item.Current="Error";item.Status=ex.Message;}
        }
    }

    private async void ApplyOptimizationButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || MenuItemData<WindowsOptimizationItem>(sender) is not { } item) return;
        if (item.Id == "startup") { ImprovementSections.SelectedIndex = 4; return; }
        if (!Dialogs.Confirm(this, item.Description, item.Name, item.ActionLabel)) return;
        var r = item.Id switch
        {
            "classic-menu" => _improvements.SetClassicContextMenu(true),
            "trim" => await _improvements.ApplyAsync("trim"),
            _ => await _improvements.ApplyAsync("power-balanced")
        };
        ReportChange(item.Name, r);
        await AnalyzeWindowsOptimizationsAsync();
    }

    private async void RestoreOptimizationButton_Click(object sender, RoutedEventArgs e)
    {
        if (MenuItemData<WindowsOptimizationItem>(sender) is not { Id: "classic-menu" } item) return;
        ReportChange(item.Name, _improvements.SetClassicContextMenu(false));
        await AnalyzeWindowsOptimizationsAsync();
    }

    private void ReportChange(string name, (bool Success, string Message) r)
    {
        StatusText.Text = r.Message;
        _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {name}: {r.Message}");
        AddHistory("Rendimiento", name, "rendimiento", r.Success ? "Correcto" : "Error", r.Message);
    }

    private async void RestartExplorerButton_Click(object sender,RoutedEventArgs e)
    {
        if (!Dialogs.Confirm(this, "Se cerrarán las ventanas del Explorador de archivos y la barra de tareas desaparecerá unos segundos.", "¿Reiniciar Explorer?", "Reiniciar")) return;
        var r=await _improvements.RestartExplorerAsync();
        StatusText.Text=r.Message;
    }

    private void BuildTcpSettings()
    {
        TcpSettings.Clear();
        TcpSettings.Add(new(){Id="autotuning",Options=[TcpImprovementItem.NoChange,"Normal","Desactivado","Restringido","HighlyRestricted","Experimental"],Name="TCP Auto-Tuning",Recommended="Normal",Risk="Seguro",Description="Ajusta dinámicamente la ventana de recepción TCP. En Windows moderno normalmente debe permanecer en Normal."});
        TcpSettings.Add(new(){Id="rss",Options=[TcpImprovementItem.NoChange,"Activado","Desactivado"],Name="RSS",Recommended="Activado",Risk="Seguro",Description="Reparte el procesamiento de red entre varios núcleos de CPU."});
        TcpSettings.Add(new(){Id="rsc",Name="RSC",Recommended="Según adaptador/perfil",Risk="Opcional",Description="Agrupa segmentos recibidos para reducir carga de CPU. Puede favorecer throughput, pero no siempre latencia."});
        TcpSettings.Add(new(){Id="ecn",Options=[TcpImprovementItem.NoChange,"Predeterminado","Activado","Desactivado"],Name="ECN",Recommended="Predeterminado",Risk="Opcional",Description="Notificación explícita de congestión. Depende también de la red y del extremo remoto."});
        TcpSettings.Add(new(){Id="mtu",Name="MTU",Recommended="Detectar / 1500 habitual",Risk="Avanzado",Description="Tamaño máximo de paquete. VPN, PPPoE y otros enlaces pueden requerir otros valores."});
        TcpSettings.Add(new(){Id="dns",Name="DNS",Recommended="Según preferencia",Risk="Seguro",Description="Servidor de resolución de nombres. Es independiente de la mayoría de parámetros TCP."});
        foreach(var item in TcpSettings) item.PropertyChanged+=(_,e)=>{if(e.PropertyName==nameof(TcpImprovementItem.PendingValue))UpdatePendingTcpCount();};
        TcpSettings.Add(new(){Id="nagle",Name="Nagle / TCPNoDelay",Recommended="Sin modificar",Risk="Avanzado",Description="No es una aceleración universal. Solo debe tocarse para casos concretos y medidos."});
    }

    private async Task AnalyzeTcpSettingsAsync()
    {
        var raw=await _improvements.AnalyzeAsync("network");
        string FindValue(params string[] terms)
        {
            foreach(var line in raw.Replace("\r","").Split('\n'))
                if(terms.Any(term=>line.Contains(term,StringComparison.OrdinalIgnoreCase)))
                { var parts=line.Split(':',2); if(parts.Length==2)return parts[1].Trim(); }
            return "No detectado";
        }
        foreach(var item in TcpSettings)
        {
            item.Current=item.Id switch {
                "autotuning"=>FindValue("Nivel de ajuste automático","Receive Window Auto-Tuning"),
                "rss"=>FindValue("escalado de lado de recepción","escalado en lado de recepción","Receive-Side Scaling"),
                "rsc"=>FindValue("fusión de segmento","combinación de segmentos","Receive Segment Coalescing"),
                "ecn"=>FindValue("Funcionalidad de ECN","Funcionalidad ECN","ECN Capability"),
                "mtu"=>_improvements.ActiveMtu(),
                "dns"=>_improvements.ActiveDns(),
                "nagle"=>"Sin cambios de Decyber Tools",
                _=>"No detectado"};
            var n=item.Current.ToLowerInvariant();
            item.Status=item.Id switch {
                "autotuning" when n.Contains("normal")=>"Correcto",
                "rss" when n.Contains("habil")||n.Contains("enabled")=>"Correcto",
                "autotuning" or "rss"=>"Revisar",
                _=>"Informativo"};
            item.Current=n switch { "enabled" or "habilitado"=>"Activado", "disabled" or "deshabilitado"=>"Desactivado", "normal"=>"Normal", "default"=>"Predeterminado", _=>item.Current };
        }
        _networkOutput=raw;
    }

    private void UpdatePendingTcpCount()
    {
        var count=TcpSettings.Count(i=>!string.IsNullOrWhiteSpace(i.PendingValue));
        ApplyTcpChangesButton.Content=count==0?"Aplicar cambios":$"Aplicar cambios ({count})";
        ApplyTcpChangesButton.IsEnabled=count>0;
    }

    private void DiscardTcpChanges_Click(object sender,RoutedEventArgs e)
    {
        foreach(var item in TcpSettings)item.PendingValue="";
        UpdatePendingTcpCount();
        StatusText.Text="Cambios TCP/IP pendientes descartados.";
    }

    private async void ApplyTcpChanges_Click(object sender,RoutedEventArgs e)
    {
        var pending=TcpSettings.Where(i=>!string.IsNullOrWhiteSpace(i.PendingValue)).ToList();
        if(pending.Count==0)return;
        var summary=string.Join("\n",pending.Select(i=>$"• {i.Name}: {i.Current} → {i.PendingValue}"));
        if(!Dialogs.Confirm(this, $"Se aplicarán {pending.Count} cambios, uno a uno:\n\n{summary}", "Aplicar cambios TCP/IP"))return;

        SetBusy(true,"Aplicando cambios TCP/IP…");
        var okCount=0;var failCount=0;
        try
        {
            foreach(var item in pending)
            {
                StatusText.Text=$"Aplicando {item.Name}…";
                var r=await _improvements.ApplyTcpSettingAsync(item.Id,item.PendingValue);
                _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] TCP/IP {item.Name}: {item.Current} -> {item.PendingValue}: {r.Message}");
                if(r.Success){item.Status="Aplicado";item.PendingValue="";okCount++;AddHistory("Rendimiento",item.Name,item.Id,"Correcto",r.Message);}
                else{item.Status="Error";failCount++;}
                    }
            await AnalyzeTcpSettingsAsync();
            StatusText.Text=$"TCP/IP: {okCount} cambios aplicados, {failCount} con error.";
        }
        finally{SetBusy(false);UpdatePendingTcpCount();}
    }

    private async void ImprovementSections_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || (ImprovementSections.SelectedItem as ListBoxItem)?.Tag is not string id) return;
        foreach (var (key, panel) in new (string, FrameworkElement)[] { ("summary", SummaryImprovementPanel), ("network", NetworkImprovementPanel), ("storage", StorageImprovementPanel), ("power", PowerImprovementPanel), ("startup", StartupImprovementPanel) })
            panel.Visibility = key == id ? Visibility.Visible : Visibility.Collapsed;
        if (_analyzed.Add(id)) await AnalyzeModuleAsync(id);
    }

    private readonly HashSet<string> _analyzed = ["summary"];

    private async Task AnalyzeModuleAsync(string id)
    {
        try
        {
            if (id == "network") { await AnalyzeTcpSettingsAsync(); return; }
            var box = id switch { "storage" => StorageDetails, "power" => PowerDetails, _ => StartupDetails };
            box.Text = "Analizando…";
            box.Text = await _improvements.AnalyzeAsync(id);
        }
        catch (Exception ex)
        {
            _analyzed.Remove(id);
            StatusText.Text = "No se pudo completar el análisis: " + ex.Message;
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] ERROR análisis {id}: {ex}");
        }
    }

    private async void AnalyzeModuleButton_Click(object sender, RoutedEventArgs e) => await AnalyzeModuleAsync((string)((Button)sender).Tag);

    private async void ApplyModuleAction_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button { Tag: string action }) return;
        var (name, text) = action switch
        {
            "trim" => ("Activar TRIM", "Windows avisará al SSD de los bloques que ya no usa. Es lo normal en cualquier SSD o NVMe."),
            "power-balanced" => ("Usar el plan Equilibrado", "Es el recomendado para el uso general."),
            _ => ("Usar el plan Alto rendimiento", "Puede subir el consumo y la temperatura del equipo.")
        };
        if (!Dialogs.Confirm(this, text + " Windows pedirá permiso de administrador.", name, "Aplicar")) return;
        ReportChange(name, await _improvements.ApplyAsync(action));
        await AnalyzeModuleAsync(action == "trim" ? "storage" : "power");
        await AnalyzeWindowsOptimizationsAsync();
    }

    private async void RestoreNetwork_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !Dialogs.Confirm(this, "Auto-Tuning en Normal, RSS activado y ECN predeterminado. Windows pedirá permiso de administrador.", "¿Volver a los valores de Windows?", "Aplicar")) return;
        ReportChange("Valores de red de Windows", await _improvements.ApplyAsync("network-restore"));
        await AnalyzeModuleAsync("network");
    }

    private void ShowNetworkOutput_Click(object sender, RoutedEventArgs e) => Dialogs.ShowText(this, _networkOutput.Length == 0 ? "El análisis todavía no ha terminado." : _networkOutput, "Configuración de red");

    private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (History.Count == 0) return;
        if (!Dialogs.Confirm(this, "¿Borrar todo el historial guardado por Decyber Tools?", "Borrar historial")) return;
        History.Clear(); _storage.ClearHistory(); StatusText.Text = "Historial borrado.";
    }

    private void Setting_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings || !IsInitialized) return;
        _settings = new AppSettings
        {
            Theme = (string)((ComboBoxItem)SettingsTheme.SelectedItem).Tag,
            SilentUpdates = SettingsSilentUpdates.IsChecked == true, SilentInstalls = SettingsSilentInstalls.IsChecked == true,
            UpdateApp = SettingsUpdateApp.IsChecked == true,
            CheckUpdatesOnStartup = SettingsCheckUpdatesOnStartup.IsChecked == true, IncludeUnknown = SettingsIncludeUnknown.IsChecked == true,
            IncludePinned = SettingsIncludePinned.IsChecked == true, EnableNotifications = SettingsEnableNotifications.IsChecked == true
        };
        SilentCheckBox.IsChecked = _settings.SilentUpdates;
        InstallSilentCheckBox.IsChecked = _settings.SilentInstalls;
        ApplyTheme();
        UpdateCounters();
        try { _storage.SaveSettings(_settings); StatusText.Text = "Ajustes guardados."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StatusText.Text = "No se pudieron guardar los ajustes: " + ex.Message; }
    }

    private void ResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _settings = new AppSettings(); ApplySettingsToUi(); UpdateCounters(); _storage.SaveSettings(_settings); StatusText.Text = "Ajustes restablecidos.";
    }

    private bool FilterCatalog(object obj)
    {
        if (obj is not SoftwareItem item) return false; var category = CategoryComboBox?.SelectedIndex > 0 ? CategoryComboBox.SelectedItem.ToString()! : ""; var text = CatalogFilterTextBox?.Text?.Trim() ?? "";
        return (_pack is null || _pack.Contains(item.Id)) && (category.Length == 0 || item.Category == category) && (text.Length == 0 || item.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Id.Contains(text, StringComparison.OrdinalIgnoreCase) || item.Description.Contains(text, StringComparison.OrdinalIgnoreCase));
    }
    // Filtrar por texto o categoría busca en todo el catálogo, no dentro del pack.
    private void CatalogFilter_Changed(object sender, EventArgs e) { if (CatalogView is null) return; if (_pack is null) CatalogView.Refresh(); else ShowPack(AllPacksButton, null); }
    private void SelectAllCheckBox_Click(object sender, RoutedEventArgs e) { var value = SelectAllCheckBox.IsChecked == true; foreach (var item in Updates) item.IsSelected = value; UpdateCounters(); }
    private void Package_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(PackageUpdate.IsSelected)) Dispatcher.Invoke(UpdateCounters); }
    private void SoftwareItem_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(SoftwareItem.IsSelected)) Dispatcher.Invoke(UpdateInstallCounter); }
    private void InstalledPackage_PropertyChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(InstalledPackage.IsSelected)) Dispatcher.Invoke(UpdateUninstallCounter); }

    private void UpdateCounters()
    {
        var selected = Updates.Count(x => x.IsSelected);
        CountText.Text = !_updatesChecked ? "Pulsa Buscar para consultar WinGet." : Updates.Count == 0 ? "Todo está al día." : $"{Plural(Updates.Count, "disponible", "disponibles")}, {Plural(selected, "seleccionada", "seleccionadas")}";
        SetAction(UpdateSelectedButton, "Actualizar", selected);
        SelectAllCheckBox.IsEnabled = !_busy && Updates.Count > 0;
        SelectAllCheckBox.IsChecked = selected == 0 ? false : selected == Updates.Count ? true : null;

        UpdatesEmpty.Visibility = Updates.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdatesEmptyText.Text = _updatesChecked ? "Todo está al día" : "Todavía no se han buscado actualizaciones";
        UpdatesBadge.Visibility = _settings.EnableNotifications && Updates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdatesBadgeText.Text = Updates.Count.ToString();
        HomeUpdatesText.Text = _updatesChecked ? Updates.Count.ToString() : "—";
        HomeUpdatesCaption.Text = !_updatesChecked ? "Actualizaciones sin comprobar" : Updates.Count == 0 ? "Todo está al día" : Updates.Count == 1 ? "actualización disponible" : "actualizaciones disponibles";
    }

    private static string Plural(int count, string one, string many) => $"{count} {(count == 1 ? one : many)}";
    private void SetAction(Button button, string verb, int count) { button.Content = count == 0 ? verb : $"{verb} ({count})"; button.IsEnabled = !_busy && count > 0; }
    private void UpdateInstallCounter() => SetAction(InstallSelectedButton, "Instalar", Catalog.Concat(SearchResults).Where(x => x.IsSelected && x.CanInstall).DistinctBy(x => x.Id, StringComparer.OrdinalIgnoreCase).Count());
    private void UpdateUninstallCounter() => SetAction(UninstallSelectedButton, "Desinstalar", InstalledPackages.Count(x => x.IsSelected));

    private void SetBusy(bool busy, string? text = null)
    {
        _busy = busy;
        RefreshButton.IsEnabled = !busy; UpdatesGrid.IsEnabled = !busy; SilentCheckBox.IsEnabled = !busy; HomeRefreshButton.IsEnabled = !busy; TweakGrid.IsEnabled = !busy; TweakApplyButton.IsEnabled = !busy;
        ProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Hidden;
        if (!busy) { OperationPanel.Visibility = OperationNext.Visibility = Visibility.Collapsed; _queueCancelled = _queuePaused = false; PauseQueueButton.Content = "Pausar"; }
        UpdateQueueStatus();
        CatalogGrid.IsEnabled = !busy; SearchResultsGrid.IsEnabled = !busy; WingetSearchButton.IsEnabled = !busy; CategoryComboBox.IsEnabled = !busy; CatalogFilterTextBox.IsEnabled = !busy; InstallSilentCheckBox.IsEnabled = !busy;
        UpdateBannerButton.IsEnabled = !busy; AllPacksButton.IsEnabled = !busy; BasicProfileButton.IsEnabled = !busy; TechProfileButton.IsEnabled = !busy; NetworkProfileButton.IsEnabled = !busy; MediaProfileButton.IsEnabled = !busy; SecurityProfileButton.IsEnabled = !busy; ProtonProfileButton.IsEnabled = !busy; ClearProfileButton.IsEnabled = !busy; RefreshCatalogButton.IsEnabled = !busy;
        InstalledGrid.IsEnabled = !busy; RefreshInstalledButton.IsEnabled = !busy; InstalledFilterTextBox.IsEnabled = !busy;
        if (text is not null) StatusText.Text = text; UpdateCounters(); UpdateInstallCounter(); UpdateUninstallCounter();
        if (!busy && _installedWaiting) Dispatcher.BeginInvoke(async () =>
        {
            if (_busy) return; // ha empezado otra operación: se reintenta cuando termine
            _installedWaiting = false;
            if (MainTabs.SelectedIndex == 3 && !_installedLoaded) await RefreshInstalledAsync();
        });
    }

    private void LogButton_Click(object sender, RoutedEventArgs e)
    {
        Dialogs.ShowText(this, _log.Length == 0 ? "Todavía no hay entradas en el registro." : _log.ToString(), "Registro");
    }
}