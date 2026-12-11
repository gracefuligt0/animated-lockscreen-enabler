using System;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Windows.Markup;
using System.Reflection;

namespace Afterglow.Sync
{
    internal static class SyncTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        private static void Select(string dir, string path)
        {
            var config = new { profile = new { general = new { wallpaperconfig = new {
                selectedwallpapers = new { Monitor0 = new { file = path } }
            } } } };
            File.WriteAllText(Path.Combine(dir, "config.json"), new JavaScriptSerializer().Serialize(config));
        }

        private static void TestSwitches(string home, string fixture)
        {
            var store = new LoopStore(home);
            string first = Path.Combine(home, "first.mp4");
            string second = Path.Combine(home, "second.mp4");
            File.Copy(fixture, first);
            File.Copy(fixture, second);
            Action<string> ignore = delegate { };
            Select(home, first);
            var a = Wallpaper.Selected(home);
            store.Prepare(home, a, CancellationToken.None, ignore);
            Check(store.IsCurrent(a), "First sync");
            Select(home, second);
            var b = Wallpaper.Selected(home);
            Check(!store.IsCurrent(b), "Selection change missed");
            bool cancelled = false;
            try { store.Prepare(home, b, new CancellationToken(true), ignore); }
            catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && store.IsCurrent(a), "Cancelled work replaced the active loop");
            store.Prepare(home, b, CancellationToken.None, ignore);
            Check(store.IsCurrent(b), "Second sync");
            bool stale = false;
            try { store.Prepare(home, a, CancellationToken.None, ignore); }
            catch (OperationCanceledException) { stale = true; }
            Check(stale && store.IsCurrent(b), "Old selection won a race");
            Select(home, first);
            File.WriteAllText(first, "invalid MP4");
            bool rejected = false;
            try { store.Prepare(home, Wallpaper.Selected(home), CancellationToken.None, ignore); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && store.IsCurrent(b), "Invalid recording replaced the active loop");
            Check(Directory.GetFiles(store.Folder).Length == 1, "Leftover recording");
            Console.WriteLine("PASS  Automatic selection, replacement, cancellation, stale results and invalid files");
        }

        private static void RecordTest()
        {
            var app = new Application();
            Exception failure = null;
            var window = new Window { Content = new Landscape(), Width = 640, Height = 360,
                ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize };
            window.Loaded += async delegate
            {
                IntPtr handle = new WindowInteropHelper(window).Handle;
                try
                {
                    await Task.Run(delegate
                    {
                        using (var output = new MemoryStream())
                        {
                            RenderWindow.RecordWindow(handle, output, 2, CancellationToken.None);
                            Check(output.Length > 4096, "Empty recording");
                        }
                    });
                }
                catch (Exception ex) { failure = ex; }
                finally { window.Close(); }
            };
            app.Run(window);
            if (failure != null) throw failure;
            Console.WriteLine("PASS  Isolated render window and Windows H.264 encoder");
        }

        [STAThread]
        private static int Main(string[] args)
        {
            var home = Path.Combine(Path.GetTempPath(), "AfterglowSync-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            try
            {
                TestSwitches(home, args[0]);
                using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sync.xaml"))
                {
                    var window = (Window)XamlReader.Load(resource);
                    Check(window.FindName("Video") != null, "Missing preview");
                    window.Close();
                }
                Console.WriteLine("PASS  Sync settings window");
                if (args.Length > 1) RecordTest();
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
            finally { Directory.Delete(home, true); }
        }
    }
}
