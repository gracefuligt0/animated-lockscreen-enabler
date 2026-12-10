using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

namespace Afterglow
{
    internal sealed class SettingsWindow
    {
        private readonly Window window;
        private readonly Preferences options;
        private readonly ContentControl host;
        private readonly TextBlock status;
        private readonly CheckBox fit, sound;
        private VideoSource source;
        private Playback player;

        internal static Window Create(Preferences options)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Settings.xaml"))
                return new SettingsWindow((Window)XamlReader.Load(stream), options).window;
        }

        private SettingsWindow(Window window, Preferences options)
        {
            this.window = window;
            this.options = options;
            window.MaxHeight = Math.Max(window.MinHeight, SystemParameters.WorkArea.Height);
            host = Control<ContentControl>("CanvasHost");
            status = Control<TextBlock>("Status");
            fit = Control<CheckBox>("Fit");
            sound = Control<CheckBox>("Sound");
            fit.IsChecked = options.Fit;
            sound.IsChecked = options.Sound;
            if (!Select(options.Source))
            {
                string error = status.Text;
                Select(null);
                status.Text = error;
            }
            fit.Click += delegate { options.Fit = fit.IsChecked == true; Render(); };
            sound.Click += delegate { options.Sound = sound.IsChecked == true; };
            Control<Button>("Browse").Click += delegate
            {
                var dialog = new OpenFileDialog {
                    Title = "Choose a video or Wallpaper Engine project",
                    Filter = "Videos and projects|*.mp4;*.m4v;*.wmv;*.avi;*.mov;project.json|Wallpaper Engine project|project.json|Video files|*.mp4;*.m4v;*.wmv;*.avi;*.mov"
                };
                if (!string.IsNullOrEmpty(options.Source))
                    dialog.InitialDirectory = Path.GetDirectoryName(options.Source);
                if (dialog.ShowDialog(window) == true) Select(dialog.FileName);
            };
            Control<Button>("Reset").Click += delegate { Select(null); };
            Control<Button>("Preview").Click += delegate
            {
                player.Dispose();
                host.Content = null;
                window.Hide();
                ScreenSession.Fullscreen(source, options, delegate
                {
                    window.Show();
                    window.Activate();
                    Render();
                });
            };
            Control<Button>("Save").Click += delegate
            {
                try { options.Save(Preferences.FileName); }
                catch (Exception ex) { status.Text = "Could not save settings. " + ex.Message; return; }
                window.Close();
            };
            Control<Button>("Cancel").Click += delegate { window.Close(); };
            window.Closed += delegate { if (player != null) player.Dispose(); };
        }

        private T Control<T>(string name) where T : class { return (T)window.FindName(name); }

        private bool Select(string path)
        {
            try { source = VideoSource.Open(path); }
            catch (Exception ex) { status.Text = ex.Message; return false; }
            options.Source = path;
            status.Text = "";
            Control<TextBlock>("SceneTitle").Text = source.Title;
            Control<TextBlock>("Kind").Text = source.Kind;
            Control<Button>("Reset").IsEnabled = source.Video != null;
            fit.IsEnabled = sound.IsEnabled = source.Video != null;
            Render();
            return true;
        }

        private void Render()
        {
            if (player != null) player.Dispose();
            player = new Playback(source, options, false);
            player.Failed += delegate(string message) { status.Text = message; };
            host.Content = player;
        }
    }
}
