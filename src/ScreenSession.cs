using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Afterglow
{
    internal static class ScreenSession
    {
        internal static void Fullscreen(VideoSource source, Preferences options, Action finished)
        {
            var windows = new List<Window>();
            var players = new List<Playback>();
            var origin = Forms.Cursor.Position;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            bool closing = false;
            Action stop = delegate
            {
                if (closing) return;
                closing = true;
                timer.Stop();
                foreach (var player in players) player.Dispose();
                foreach (var window in windows) if (window.IsVisible) window.Close();
                finished();
            };

            foreach (var display in Forms.Screen.AllScreens)
            {
                var player = new Playback(source, options, display.Primary);
                var window = new Window {
                    Title = "Afterglow", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, Topmost = true, Background = Brushes.Black, Cursor = Cursors.None,
                    WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = display.Primary,
                    Content = player
                };
                var bounds = display.Bounds;
                window.SourceInitialized += delegate
                {
                    Native.SetWindowPos(new WindowInteropHelper(window).Handle, new IntPtr(-1),
                        bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0010);
                };
                window.PreviewKeyDown += delegate { stop(); };
                window.PreviewMouseDown += delegate { stop(); };
                window.PreviewMouseWheel += delegate { stop(); };
                window.PreviewTouchDown += delegate { stop(); };
                window.Closed += delegate { stop(); };
                players.Add(player);
                windows.Add(window);
                window.Show();
                if (display.Primary) window.Activate();
            }
            timer.Tick += delegate
            {
                var position = Forms.Cursor.Position;
                if (Math.Abs(position.X - origin.X) > 4 || Math.Abs(position.Y - origin.Y) > 4) stop();
            };
            timer.Start();
        }

        internal static void Preview(IntPtr parent, VideoSource source, Preferences options, Action finished)
        {
            Native.Rect rect;
            if (!Native.IsWindow(parent) || !Native.GetClientRect(parent, out rect)) { finished(); return; }
            var parameters = new HwndSourceParameters("Afterglow preview") {
                ParentWindow = parent, WindowStyle = 0x50000000, PositionX = 0, PositionY = 0,
                Width = Math.Max(1, rect.Right), Height = Math.Max(1, rect.Bottom)
            };
            var host = new HwndSource(parameters);
            var player = new Playback(source, options, false);
            host.RootVisual = player;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += delegate
            {
                Native.Rect next;
                if (!Native.IsWindow(parent) || !Native.GetClientRect(parent, out next)) { host.Dispose(); return; }
                if (next.Right == rect.Right && next.Bottom == rect.Bottom) return;
                rect = next;
                Native.SetWindowPos(host.Handle, IntPtr.Zero, 0, 0, rect.Right, rect.Bottom, 0x0014);
            };
            host.Disposed += delegate { timer.Stop(); player.Dispose(); finished(); };
            timer.Start();
        }
    }
}
