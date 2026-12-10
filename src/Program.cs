using System;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;

[assembly: AssemblyTitle("Afterglow")]
[assembly: AssemblyProduct("Afterglow")]
[assembly: AssemblyDescription("Video screen saver for Windows")]

namespace Afterglow
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Command command = Command.Parse(args);
            if (command.Mode == Mode.Ignore) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += delegate
            {
                var options = Preferences.Read(Preferences.FileName);
                if (command.Mode == Mode.Settings)
                {
                    var window = SettingsWindow.Create(options);
                    if (Native.IsWindow(command.Parent))
                        new WindowInteropHelper(window).Owner = command.Parent;
                    window.Closed += delegate { app.Shutdown(); };
                    window.Show();
                    return;
                }
                VideoSource source;
                try { source = VideoSource.Open(options.Source); }
                catch (Exception) { source = VideoSource.Open(null); }
                if (command.Mode == Mode.Preview)
                    ScreenSession.Preview(command.Parent, source, options, app.Shutdown);
                else
                    ScreenSession.Fullscreen(source, options, app.Shutdown);
            };
            app.Run();
        }
    }
}
