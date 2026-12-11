using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Afterglow.Sync
{
    internal static class RenderWindow
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string windowClass, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out int process);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr handle, IntPtr dc, uint flags);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr handle, out Bounds rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr handle, IntPtr after,
            int x, int y, int width, int height, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds { internal int Left, Top, Right, Bottom; }

        private static void Command(string engine, string args)
        {
            string exe = Path.Combine(engine, "wallpaper32.exe");
            if (!File.Exists(exe)) exe = Path.Combine(engine, "wallpaper64.exe");
            using (Process.Start(new ProcessStartInfo(exe, "-control " + args) {
                WorkingDirectory = engine, UseShellExecute = false, CreateNoWindow = true
            })) { }
        }

        private static bool IsRenderer(IntPtr handle, string engine)
        {
            int pid;
            if (handle == IntPtr.Zero || GetWindowThreadProcessId(handle, out pid) == 0) return false;
            using (var app = Process.GetProcessById(pid))
            {
                string path = app.MainModule.FileName;
                foreach (string name in new[] { "wallpaper32.exe", "wallpaper64.exe", @"bin\webwallpaper64.exe", @"bin\webwallpaper32.exe" })
                    if (string.Equals(path, Path.Combine(engine, name), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        internal static void Record(string engine, string project, Stream output, CancellationToken cancel)
        {
            string title = "Afterglow " + Guid.NewGuid().ToString("N");
            var screen = Screen.PrimaryScreen.Bounds;
            int width = screen.Width & ~1;
            int height = screen.Height & ~1;
            int x = SystemInformation.VirtualScreen.Right + 64;
            string args = string.Format("openWallpaper -file \"{0}\" -playInWindow \"{1}\" -width {2} -height {3} -x {4} -y 0 -borderless 1",
                project, title, width, height, x);
            Command(engine, args);
            try
            {
                var wait = Stopwatch.StartNew();
                IntPtr window;
                do
                {
                    if (cancel.WaitHandle.WaitOne(200)) cancel.ThrowIfCancellationRequested();
                    window = FindWindow(null, title);
                    if (wait.Elapsed.TotalSeconds > 20) throw new IOException("Wallpaper Engine did not open the render window.");
                } while (!IsRenderer(window, engine));
                SetWindowPos(window, IntPtr.Zero, x, 0, width, height, 0x0014);
                if (cancel.WaitHandle.WaitOne(3000)) cancel.ThrowIfCancellationRequested();
                if (!IsRenderer(window, engine)) throw new IOException("The wallpaper window closed.");
                RecordWindow(window, output, 15, cancel);
            }
            finally { Command(engine, "closeWallpaper -location \"" + title + "\""); }
        }

        internal static void RecordWindow(IntPtr handle, Stream output, int seconds, CancellationToken cancel)
        {
            Bounds bounds;
            if (!GetClientRect(handle, out bounds)) throw new IOException("Cannot read the wallpaper window size.");
            int width = (bounds.Right - bounds.Left) & ~1;
            int height = (bounds.Bottom - bounds.Top) & ~1;
            if (width < 32 || height < 32 || width > 8192 || height > 4320)
                throw new IOException("The wallpaper window has an invalid size.");

            using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb))
                Encoder.Record(output, width, height, seconds, () => Paint(handle, bitmap), cancel);
        }

        private static byte[] Paint(IntPtr handle, Bitmap bitmap)
        {
            using (var graphics = Graphics.FromImage(bitmap))
            {
                IntPtr dc = graphics.GetHdc();
                try { if (!PrintWindow(handle, dc, 3)) return null; }
                finally { graphics.ReleaseHdc(dc); }
            }
            var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, bitmap.PixelFormat);
            try
            {
                byte[] pixels = new byte[bitmap.Width * bitmap.Height * 4];
                // MediaStreamSource expects bottom-up ARGB32 rows.
                for (int row = 0; row < bitmap.Height; row++)
                    Marshal.Copy(data.Scan0 + row * data.Stride, pixels,
                        (bitmap.Height - 1 - row) * data.Stride, data.Stride);
                return pixels;
            }
            finally { bitmap.UnlockBits(data); }
        }
    }
}
