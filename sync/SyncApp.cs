using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Afterglow Sync")]
[assembly: AssemblyProduct("Afterglow")]

namespace Afterglow.Sync
{
    internal sealed class SyncApp
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private readonly Window window;
        private readonly TextBlock status, title;
        private readonly MediaElement preview;
        private readonly Forms.NotifyIcon icon;
        private readonly LoopStore store;
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly string engineFile;
        private string engine;
        private CancellationTokenSource recording;
        private string preparing;
        private DateTime retry;
        private bool checking, quitting, refresh;

        [STAThread]
        private static int Main(string[] args)
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\AfterglowSync", out first))
            {
                if (!first)
                {
                    MessageBox.Show("Afterglow Sync is already running. Open it from the notification area.");
                    return 0;
                }
                try
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var sync = new SyncApp(AppDomain.CurrentDomain.BaseDirectory);
                    if (Array.IndexOf(args, "--tray") < 0) sync.window.Show();
                    sync.timer.Start();
                    app.Dispatcher.BeginInvoke(new Action(sync.Poll));
                    return app.Run();
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message, "Afterglow Sync");
                    return 1;
                }
            }
        }

        private SyncApp(string home)
        {
            store = new LoopStore(home);
            engineFile = Path.Combine(home, "engine-folder.txt");
            engine = File.Exists(engineFile) ? File.ReadAllText(engineFile).Trim() : Wallpaper.FindEngine();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sync.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.MaxHeight = SystemParameters.WorkArea.Height;
            title = Element<TextBlock>("TitleText");
            status = Element<TextBlock>("Status");
            preview = Element<MediaElement>("Video");
            preview.MediaEnded += delegate { preview.Position = TimeSpan.Zero; preview.Play(); };
            preview.MediaFailed += delegate { Element<TextBlock>("Placeholder").Text = "Preview unavailable"; };
            icon = new Forms.NotifyIcon {
                Text = "Afterglow Sync", Icon = System.Drawing.SystemIcons.Application,
                Visible = true, ContextMenuStrip = new Forms.ContextMenuStrip()
            };
            icon.DoubleClick += delegate { Show(); };
            icon.ContextMenuStrip.Items.Add("Open Afterglow Sync", null, delegate { Show(); });
            icon.ContextMenuStrip.Items.Add("Quit", null, delegate
            {
                quitting = true;
                timer.Stop();
                if (recording != null) recording.Cancel();
                else Quit();
            });
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (!quitting) { e.Cancel = true; window.Hide(); }
            };
            window.IsVisibleChanged += delegate { UpdatePreview(); };
            Element<Button>("Hide").Click += delegate { window.Hide(); };
            Element<Button>("Refresh").Click += delegate { Resync(); };
            Element<Button>("Choose").Click += delegate
            {
                var dialog = new OpenFileDialog { Title = "Locate Wallpaper Engine", Filter = "Wallpaper Engine|wallpaper32.exe;wallpaper64.exe" };
                if (dialog.ShowDialog(window) != true) return;
                string path = Path.GetDirectoryName(dialog.FileName);
                if (!File.Exists(Path.Combine(path, "config.json"))) { status.Text = "Choose the installation containing config.json."; return; }
                try { File.WriteAllText(engineFile, path); engine = path; Resync(); }
                catch (Exception error) { status.Text = error.Message; }
            };
            Element<Button>("Copy").Click += delegate
            {
                try { Clipboard.SetText(store.Folder); status.Text = "Copied " + store.Folder; }
                catch (Exception error) { status.Text = error.Message; }
            };
            Element<Button>("Folder").Click += delegate
            {
                try { Process.Start("explorer.exe", "\"" + store.Folder + "\""); }
                catch (Exception error) { status.Text = error.Message; }
            };
            var startup = Element<CheckBox>("Startup");
            string command = "\"" + Assembly.GetExecutingAssembly().Location + "\" --tray";
            try
            {
                using (var run = Registry.CurrentUser.OpenSubKey(RunKey))
                    startup.IsChecked = run != null && (string)run.GetValue("AfterglowSync") == command;
            }
            catch (System.Security.SecurityException) { startup.IsEnabled = false; }
            startup.Click += delegate
            {
                try
                {
                    using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (startup.IsChecked == true) run.SetValue("AfterglowSync", command);
                        else run.DeleteValue("AfterglowSync", false);
                    }
                }
                catch (Exception error) { startup.IsChecked = startup.IsChecked != true; status.Text = error.Message; }
            };
            timer.Tick += delegate { Poll(); };
        }

        private T Element<T>(string name) where T : class { return (T)window.FindName(name); }

        private void Show()
        {
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
        }

        private void Quit()
        {
            icon.Visible = false;
            icon.Dispose();
            preview.Close();
            Application.Current.Shutdown();
        }

        private void UpdatePreview()
        {
            preview.Close();
            if (!window.IsVisible || recording != null || !File.Exists(store.Movie)) return;
            preview.Source = new Uri(store.Movie);
            preview.Play();
        }

        private void Resync()
        {
            refresh = true;
            retry = DateTime.MinValue;
            if (recording != null) recording.Cancel();
            Poll();
        }

        private async void Poll()
        {
            if (checking || quitting || DateTime.UtcNow < retry) return;
            checking = true;
            Wallpaper item;
            try
            {
                if (engine == null) engine = Wallpaper.FindEngine();
                string path = engine;
                item = await Task.Run(() => Wallpaper.Selected(path));
                if (quitting || engine != path) return;
                if (recording != null)
                {
                    if (preparing != item.Key) recording.Cancel();
                    return;
                }
                title.Text = item.Title;
                if (!refresh && store.IsCurrent(item))
                {
                    if (preparing != item.Key) status.Text = "Ready · Watching for wallpaper changes";
                    preparing = item.Key;
                    return;
                }
            }
            catch (Exception error) { status.Text = error.Message; preparing = null; return; }
            finally { checking = false; }

            refresh = false;
            preparing = item.Key;
            string currentEngine = engine;
            recording = new CancellationTokenSource();
            var token = recording.Token;
            preview.Close();
            Element<TextBlock>("Placeholder").Text = "Preparing your wallpaper…";
            try
            {
                await Task.Run(() => store.Prepare(currentEngine, item, token,
                    message => window.Dispatcher.Invoke(new Action(() => status.Text = message))));
                status.Text = "Ready · Watching for wallpaper changes";
            }
            catch (OperationCanceledException) { status.Text = "Waiting for the latest selection…"; }
            catch (Exception error)
            {
                status.Text = error.Message + " Retrying in 30 seconds.";
                retry = DateTime.UtcNow.AddSeconds(30);
            }
            finally
            {
                recording.Dispose();
                recording = null;
                if (quitting) Quit();
                else UpdatePreview();
            }
        }
    }
}
