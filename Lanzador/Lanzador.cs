// Lanzador de Decyber Tools. Se compila con el compilador de .NET Framework incluido en Windows (C# 5), de modo
// que arranca en cualquier Windows 11 aunque falte .NET 10. Comprueba el runtime, ofrece instalarlo y abre la aplicación.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Decyber Tools")]
[assembly: AssemblyProduct("Decyber Tools")]
[assembly: AssemblyCompany("Decybersec")]
[assembly: AssemblyCopyright("© 2026 Decybersec")]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: AssemblyFileVersion("0.9.0.0")]

namespace DecyberTools.Lanzador
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app", "DecyberTools.exe");
            if (!File.Exists(app))
            {
                MessageBox.Show("Falta la carpeta «app». Descomprime el archivo completo o vuelve a instalar Decyber Tools.", "Decyber Tools", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            var root = Runtime.Find();
            if (root == null)
            {
                using (var form = new InstallForm()) { Application.Run(form); root = form.Root; }
                if (root == null) return;
            }
            try { Runtime.Launch(app, root); }
            catch (Exception ex) { MessageBox.Show("No se pudo abrir Decyber Tools: " + ex.Message, "Decyber Tools", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    internal static class Runtime
    {
        internal const string ManualPage = "https://dotnet.microsoft.com/download/dotnet/10.0";
        internal static string MetadataUrl = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json";
        internal static Func<Uri, bool> TrustedUrl = u => u.Scheme == "https" && u.Host.EndsWith(".microsoft.com", StringComparison.OrdinalIgnoreCase);
        internal static Func<IEnumerable<string>> Roots = DefaultRoots;
        internal static string InstallVerb = "runas";

        /// <summary>Carpeta de .NET que contiene el runtime de escritorio 10, o null si no está.</summary>
        internal static string Find()
        {
            return Roots().Where(r => !string.IsNullOrEmpty(r)).FirstOrDefault(r => Has(r, "Microsoft.WindowsDesktop.App") && Has(r, "Microsoft.NETCore.App"));
        }

        private static IEnumerable<string> DefaultRoots()
        {
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            using (var key = hklm.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64"))
                if (key != null) yield return key.GetValue("InstallLocation") as string;
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
            yield return Environment.GetEnvironmentVariable("DOTNET_ROOT_X64");
            yield return Environment.GetEnvironmentVariable("DOTNET_ROOT");
        }

        private static bool Has(string root, string framework)
        {
            try
            {
                var folder = Path.Combine(root, "shared", framework);
                return Directory.Exists(folder) && Directory.GetDirectories(folder, "10.*")
                    .Any(d => Regex.IsMatch(Path.GetFileName(d), @"^10\.\d+\.\d+$") && File.Exists(Path.Combine(d, framework + ".deps.json")));
            }
            catch (Exception) { return false; }
        }

        internal static void Launch(string app, string root)
        {
            var info = new ProcessStartInfo(app) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(app) };
            info.EnvironmentVariables.Remove("DOTNET_ROOT_X64");
            info.EnvironmentVariables["DOTNET_ROOT"] = root;
            using (Process.Start(info)) { }
        }

        /// <summary>Descarga, comprueba e instala. El porcentaje es real: bytes descargados (0-70) y componentes instalados (70-100).</summary>
        internal static async Task InstallAsync(Action<int, string> report, Action installing, CancellationToken cancel)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var folder = Path.Combine(Path.GetTempPath(), "DecyberTools-NET-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) })
                {
                    report(0, "Buscando la última versión en Microsoft…");
                    string json;
                    using (var response = await http.GetAsync(MetadataUrl, cancel)) { response.EnsureSuccessStatusCode(); json = await response.Content.ReadAsStringAsync(); }
                    var file = ReadMetadata(json);
                    var path = Path.Combine(folder, "windowsdesktop-runtime.exe");
                    await DownloadAsync(http, file, path, report, cancel);

                    // El archivo queda abierto sin permitir escritura: nadie puede cambiarlo entre la comprobación y la instalación.
                    using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        report(70, "Comprobando el archivo…");
                        var hash = await Task.Run(() => { using (var sha = SHA512.Create()) return BitConverter.ToString(sha.ComputeHash(locked)).Replace("-", ""); });
                        if (!hash.Equals(file.Hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("El archivo descargado no coincide con el oficial de Microsoft y no se ha instalado.");
                        cancel.ThrowIfCancellationRequested();
                        installing();
                        await RunInstallerAsync(path, Path.Combine(folder, "instalacion.log"), report);
                    }
                }
            }
            finally { try { Directory.Delete(folder, true); } catch (Exception) { } }
        }

        internal sealed class RuntimeFile { public Uri Url; public string Hash; }

        internal static RuntimeFile ReadMetadata(string json)
        {
            var data = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(json);
            foreach (Dictionary<string, object> release in (System.Collections.IEnumerable)data["releases"])
            {
                object desktop;
                if (((string)release["release-version"]).Contains("-") || !release.TryGetValue("windowsdesktop", out desktop) || desktop == null) continue;
                foreach (Dictionary<string, object> f in (System.Collections.IEnumerable)((Dictionary<string, object>)desktop)["files"])
                {
                    if ((string)f["name"] != "windowsdesktop-runtime-win-x64.exe") continue;
                    var url = new Uri((string)f["url"]);
                    var hash = (string)f["hash"];
                    if (!TrustedUrl(url) || !Regex.IsMatch(hash, "^[0-9a-fA-F]{128}$")) break;
                    return new RuntimeFile { Url = url, Hash = hash };
                }
            }
            throw new InvalidOperationException("Microsoft no ofrece ahora mismo la descarga esperada.");
        }

        private static async Task DownloadAsync(HttpClient http, RuntimeFile file, string path, Action<int, string> report, CancellationToken cancel)
        {
            using (var response = await http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, cancel))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength ?? 0;
                using (var input = await response.Content.ReadAsStreamAsync())
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long done = 0;
                    while (true)
                    {
                        var read = input.ReadAsync(buffer, 0, buffer.Length, cancel);
                        if (await Task.WhenAny(read, Task.Delay(60000, cancel)) != read)
                        {
                            cancel.ThrowIfCancellationRequested();
                            throw new InvalidOperationException("La descarga se ha quedado parada. Comprueba la conexión a Internet.");
                        }
                        var count = await read;
                        if (count == 0) break;
                        await output.WriteAsync(buffer, 0, count, cancel);
                        done += count;
                        report(total > 0 ? (int)(done * 70 / total) : 0, total > 0
                            ? string.Format("Descargando: {0:0} de {1:0} MB", done / 1048576.0, total / 1048576.0)
                            : string.Format("Descargando: {0:0} MB", done / 1048576.0));
                    }
                }
            }
        }

        private static async Task RunInstallerAsync(string path, string log, Action<int, string> report)
        {
            report(70, "Windows te pedirá permiso para instalar…");
            Process process;
            try
            {
                var info = new ProcessStartInfo(path, "/install /quiet /norestart /log \"" + log + "\"") { UseShellExecute = true, Verb = InstallVerb };
                process = await Task.Run(() => Process.Start(info));
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) throw new InvalidOperationException("No has dado permiso de administrador, así que no se ha instalado nada.");
                throw;
            }
            using (process)
            {
                var watch = Stopwatch.StartNew();
                while (!process.HasExited)
                {
                    int done, total;
                    ReadLog(log, out done, out total);
                    report(70 + (total > 0 ? Math.Min(29, 30 * done / total) : 0), string.Format("Instalando{0}… {1} s",
                        total > 0 ? string.Format(": componente {0} de {1}", Math.Min(done + 1, total), total) : "", (int)watch.Elapsed.TotalSeconds));
                    await Task.Delay(300);
                }
                var code = process.ExitCode;
                if (code == 1602) throw new InvalidOperationException("La instalación se ha cancelado.");
                if (code == 1618) throw new InvalidOperationException("Windows está instalando otro programa. Espera a que termine y pulsa Reintentar.");
                // 3010 y 1641: instalado, con reinicio pendiente. 1638: ya había una versión más nueva.
                if (code != 0 && code != 3010 && code != 1641 && code != 1638) throw new InvalidOperationException("El instalador de Microsoft ha fallado (código " + code + ").");
                report(100, "Listo. Abriendo Decyber Tools…");
            }
        }

        /// <summary>Cuenta en el registro del instalador los componentes previstos y los ya instalados.</summary>
        internal static void ReadLog(string log, out int done, out int total)
        {
            done = total = 0;
            try
            {
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    var text = reader.ReadToEnd();
                    total = Regex.Matches(text, @"i201: Planned package: [^\r\n]*execute: Install").Count;
                    done = Regex.Matches(text, @"i319: Applied execute package: ").Count;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class InstallForm : Form
    {
        internal string Root;
        private readonly Label _title = new Label(), _text = new Label(), _percent = new Label();
        private readonly Button _accept = new Button(), _cancel = new Button();
        private readonly LinkLabel _manual = new LinkLabel();
        private readonly Bar _bar = new Bar();
        private CancellationTokenSource _running;
        private bool _installing;

        internal InstallForm()
        {
            var dark = IsDark();
            var back = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
            var fore = dark ? Color.White : Color.FromArgb(27, 27, 27);
            var accent = dark ? Color.FromArgb(96, 205, 255) : Color.FromArgb(0, 95, 184);
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10f);
            Text = "Decyber Tools";
            ClientSize = new Size(520, 262);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = back; ForeColor = fore;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch (Exception) { }

            // Fuente propia en cada etiqueta: con la heredada, WinForms las escala dos veces en pantallas de alta densidad.
            foreach (var label in new[] { _text, _percent, _manual }) label.Font = new Font("Segoe UI", 10f);
            _title.SetBounds(24, 20, 472, 34); _title.Font = new Font("Segoe UI Semibold", 14f);
            _text.SetBounds(24, 60, 472, 84);
            _bar.SetBounds(24, 150, 412, 6); _bar.Fill = accent; _bar.Track = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(208, 208, 208);
            _percent.SetBounds(440, 140, 56, 26); _percent.TextAlign = ContentAlignment.MiddleRight;
            _manual.SetBounds(24, 168, 472, 24); _manual.Text = "Descargarlo a mano desde la web de Microsoft"; _manual.LinkColor = _manual.ActiveLinkColor = accent;
            _manual.LinkClicked += delegate { try { Process.Start(Runtime.ManualPage); } catch (Exception) { } };
            _accept.SetBounds(232, 206, 168, 34); _cancel.SetBounds(408, 206, 88, 34);
            foreach (var b in new[] { _accept, _cancel }) { b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = _bar.Track; }
            _accept.BackColor = accent; _accept.ForeColor = dark ? Color.Black : Color.White; _accept.FlatAppearance.BorderColor = accent;
            _accept.Click += async delegate { await InstallAsync(); };
            _cancel.Click += delegate { Close(); };
            Controls.AddRange(new Control[] { _title, _text, _bar, _percent, _manual, _accept, _cancel });
            AcceptButton = _accept; CancelButton = _cancel;
            ResumeLayout(false);
            Show("Falta un componente de Microsoft", "Decyber Tools necesita .NET Desktop Runtime 10. Es gratuito y ocupa unos 60 MB de descarga.\n\n¿Instalarlo ahora? Al terminar se abrirá la aplicación.", "Instalar y continuar", false);
        }

        private void Show(string title, string text, string accept, bool failed)
        {
            _title.Text = title; _text.Text = text; _accept.Text = accept; _cancel.Text = "Salir";
            _accept.Visible = _cancel.Visible = true; _bar.Visible = _percent.Visible = false; _manual.Visible = failed;
        }

        internal async Task InstallAsync()
        {
            _accept.Visible = _manual.Visible = false; _bar.Visible = _percent.Visible = true; _cancel.Text = "Cancelar";
            _title.Text = "Instalando .NET Desktop Runtime 10";
            Report(0, "Preparando…");
            _cancel.Focus();
            _running = new CancellationTokenSource();
            string error = null;
            try
            {
                await Runtime.InstallAsync(Report, delegate { _installing = true; _cancel.Visible = false; }, _running.Token);
                Root = Runtime.Find();
                if (Root == null) error = "La instalación ha terminado, pero .NET sigue sin aparecer. Reinicia Windows y vuelve a abrir Decyber Tools.";
            }
            catch (OperationCanceledException) { error = _running.IsCancellationRequested ? "" : "Microsoft no responde. Comprueba la conexión a Internet."; }
            catch (HttpRequestException) { error = "No se pudo descargar. Comprueba la conexión a Internet."; }
            catch (Exception ex) { error = ex.Message; }
            finally { _installing = false; _running.Dispose(); _running = null; }

            if (error == null) { await Task.Delay(600); Close(); }
            else if (error == "") Close();
            else Show("No se ha podido instalar", error, "Reintentar", true);
        }

        private void Report(int percent, string text)
        {
            if (IsDisposed) return;
            if (_bar.Value != percent || _percent.Text.Length == 0) { _bar.Value = percent; _percent.Text = percent + " %"; }
            if (_text.Text != text) _text.Text = text;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Durante la instalación no se puede parar sin dejarla a medias. Durante la descarga, sí.
            if (_installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            else if (_running != null) { _running.Cancel(); e.Cancel = e.CloseReason == CloseReason.UserClosing; }
            base.OnFormClosing(e);
        }

        private static bool IsDark()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return key != null && (key.GetValue("AppsUseLightTheme") as int?) == 0;
        }

        private sealed class Bar : Control
        {
            private int _value;
            internal Color Fill, Track;
            internal Bar() { DoubleBuffered = true; }
            internal int Value { get { return _value; } set { _value = value; Invalidate(); } }
            protected override void OnPaint(PaintEventArgs e)
            {
                using (var track = new SolidBrush(Track)) e.Graphics.FillRectangle(track, ClientRectangle);
                using (var fill = new SolidBrush(Fill)) e.Graphics.FillRectangle(fill, 0, 0, Width * _value / 100, Height);
            }
        }
    }
}
