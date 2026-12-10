using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Afterglow
{
    internal static class Tests
    {
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr parent, uint command);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Native.Rect rect);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        private delegate bool VisitWindow(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(VisitWindow visit, IntPtr data);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void Reject(Action action)
        {
            try { action(); }
            catch (InvalidDataException) { return; }
            catch (IOException) { return; }
            throw new Exception("Expected the source to be rejected.");
        }

        private static void Wait(Func<bool> condition, int seconds, string error)
        {
            var clock = Stopwatch.StartNew();
            while (!condition() && clock.Elapsed.TotalSeconds < seconds)
            {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(delegate { }));
                Thread.Sleep(15);
            }
            Check(condition(), error);
        }

        [STAThread]
        private static int Main(string[] args)
        {
            string folder = Path.Combine(Path.GetTempPath(), "AfterglowTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Check(Command.Parse(new string[0]).Mode == Mode.Settings, "Default mode");
                Check(Command.Parse(new[] { "/C:42" }).Parent.ToInt64() == 42, "Settings owner");
                Check(Command.Parse(new[] { "-P", "42" }).Mode == Mode.Preview, "Preview mode");
                Check(Command.Parse(new[] { "/p:42" }).Parent.ToInt64() == 42, "Preview owner");
                Check(Command.Parse(new[] { "/p", "invalid" }).Mode == Mode.Ignore, "Invalid preview");
                Check(Command.Parse(new[] { "/s" }).Mode == Mode.Fullscreen, "Fullscreen mode");
                Check(Command.Parse(new[] { "/unknown" }).Mode == Mode.Ignore, "Unknown mode");
                Console.WriteLine("PASS  Windows command lines");

                string video = Path.Combine(folder, "loop.mp4");
                File.Copy(args[0], video);
                string project = Path.Combine(folder, "project.json");
                File.WriteAllText(project, "{\"type\":\"Video\",\"file\":\"loop.mp4\",\"title\":\"Colour study\"}");
                Check(VideoSource.Open(folder).Title == "Colour study", "Folder import");
                Check(VideoSource.Open(project).Video == video, "Manifest import");
                Check(VideoSource.Open(video).Video == video, "Direct import");
                foreach (string entry in new[] { "../loop.mp4", "C:/loop.mp4", "missing.mp4" })
                {
                    File.WriteAllText(project, "{\"type\":\"video\",\"file\":\"" + entry + "\"}");
                    Reject(delegate { VideoSource.Open(project); });
                }
                File.WriteAllText(project, "{\"type\":\"scene\",\"file\":\"loop.mp4\"}");
                Reject(delegate { VideoSource.Open(project); });
                Console.WriteLine("PASS  Video and Wallpaper Engine project imports");

                string file = Path.Combine(folder, "settings.json");
                var settings = Preferences.Read(file);
                Check(!settings.Sound && !settings.Fit && settings.Source == null, "Defaults");
                settings.Source = video;
                settings.Save(file);
                settings.Fit = true;
                settings.Save(file);
                Check(Preferences.Read(file).Fit && Preferences.Read(file).Source == video, "Save and replace");
                File.WriteAllText(file, "{bad json");
                Check(Preferences.Read(file).Source == null, "Damaged settings");
                Console.WriteLine("PASS  Settings persistence and recovery");

                var window = SettingsWindow.Create(new Preferences());
                Check(((TextBlock)window.FindName("SceneTitle")).Text == "Violet hour", "Settings title");
                window.Close();
                Console.WriteLine("PASS  Settings window and embedded scene");

                PreviewProcess();
                if (args.Length > 1)
                {
                    MediaLoop(Path.GetFullPath(args[0]));
                    FullscreenProcess();
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally { Directory.Delete(folder, true); }
        }

        private static void PreviewProcess()
        {
            var host = new HwndSource(new HwndSourceParameters("Preview test") {
                WindowStyle = unchecked((int)0x80000000), Width = 240, Height = 135 });
            var start = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Afterglow.scr"),
                "/p " + host.Handle.ToInt64()) { UseShellExecute = false };
            using (var saver = Process.Start(start))
            {
                try
                {
                    Wait(delegate { return GetWindow(host.Handle, 5) != IntPtr.Zero; }, 12, "Missing preview child");
                    Native.SetWindowPos(host.Handle, IntPtr.Zero, 0, 0, 320, 180, 0x0016);
                    Wait(delegate
                    {
                        Native.Rect rect;
                        return Native.GetClientRect(GetWindow(host.Handle, 5), out rect) && rect.Right == 320 && rect.Bottom == 180;
                    }, 5, "Preview did not resize");
                    host.Dispose();
                    Wait(delegate { return saver.HasExited; }, 7, "Orphaned preview process");
                    Check(saver.ExitCode == 0, "Preview exit");
                }
                finally
                {
                    if (!host.IsDisposed) host.Dispose();
                    if (!saver.HasExited) { saver.Kill(); saver.WaitForExit(); }
                }
            }
            Console.WriteLine("PASS  Packaged /p process, resize and parent teardown");
        }

        private static void MediaLoop(string path)
        {
            var player = new Playback(VideoSource.Open(path), new Preferences(), false);
            var media = (MediaElement)player.Children[0];
            string failure = null;
            int loops = 0;
            media.MediaFailed += delegate(object sender, ExceptionRoutedEventArgs e) { Console.Error.WriteLine(e.ErrorException); };
            media.MediaEnded += delegate { loops++; };
            player.Failed += delegate(string message) { failure = message; };
            var host = new Window { Content = player, Width = 100, Height = 80, Left = -8000, Top = -8000,
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
            try
            {
                host.Show();
                Wait(delegate { return failure != null || (loops >= 2 && media.Position.TotalMilliseconds > 100); },
                    20, "Video did not complete two loops");
                Check(failure == null, failure);
                Check(media.NaturalVideoWidth == 64 && media.IsMuted, "Decoded video or preview mute");
            }
            finally { player.Dispose(); host.Close(); }
            Console.WriteLine("PASS  H.264 decode and two playback loops");
        }

        private static void FullscreenProcess()
        {
            var start = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Afterglow.scr"), "/s")
                { UseShellExecute = false };
            using (var saver = Process.Start(start))
            {
                try
                {
                    IntPtr handle = IntPtr.Zero;
                    Wait(delegate
                    {
                        EnumWindows(delegate(IntPtr candidate, IntPtr unused)
                        {
                            uint pid;
                            GetWindowThreadProcessId(candidate, out pid);
                            if (pid != saver.Id || !IsWindowVisible(candidate)) return true;
                            handle = candidate;
                            return false;
                        }, IntPtr.Zero);
                        return handle != IntPtr.Zero;
                    }, 10, "Missing fullscreen window");
                    var bounds = System.Windows.Forms.Screen.FromHandle(handle).Bounds;
                    Native.Rect rect;
                    Check(GetWindowRect(handle, out rect) && rect.Left == bounds.Left && rect.Right == bounds.Right &&
                        rect.Top == bounds.Top && rect.Bottom == bounds.Bottom, "Fullscreen monitor coverage");
                    PostMessage(handle, 0x0100, new IntPtr(0x1B), new IntPtr(1));
                    Wait(delegate { return saver.HasExited; }, 5, "Escape did not dismiss fullscreen");
                    Check(saver.ExitCode == 0, "Fullscreen exit");
                }
                finally { if (!saver.HasExited) { saver.Kill(); saver.WaitForExit(); } }
            }
            Console.WriteLine("PASS  Packaged /s monitor coverage and Escape dismissal");
        }
    }
}
