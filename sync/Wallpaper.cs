using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Afterglow.Sync
{
    internal sealed class Wallpaper
    {
        internal string Source, Project, Title, Kind, Key;

        internal static string FindEngine()
        {
            foreach (var name in new[] { "wallpaper32", "wallpaper64" })
            {
                foreach (var process in System.Diagnostics.Process.GetProcessesByName(name))
                using (process)
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(process.MainModule.FileName);
                        if (File.Exists(Path.Combine(dir, "config.json"))) return dir;
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            }
            string steam = null;
            try { steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; }
            catch (System.Security.SecurityException) { }
            foreach (var path in new[] { steam, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") })
            {
                if (string.IsNullOrEmpty(path)) continue;
                string dir = Path.GetFullPath(Path.Combine(path, @"steamapps\common\wallpaper_engine"));
                if (File.Exists(Path.Combine(dir, "config.json"))) return dir;
            }
            return null;
        }

        private static Dictionary<string, object> ReadJson(string path)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(file))
                return serializer.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
        }

        private static Dictionary<string, object> Child(Dictionary<string, object> obj, string name)
        {
            object value;
            return obj != null && obj.TryGetValue(name, out value) ? value as Dictionary<string, object> : null;
        }

        internal static Wallpaper Selected(string engine)
        {
            if (string.IsNullOrEmpty(engine)) throw new IOException("Open Wallpaper Engine or choose its installation folder.");
            var root = ReadJson(Path.Combine(engine, "config.json"));
            foreach (var profile in root.Values.OfType<Dictionary<string, object>>())
            {
                var settings = Child(Child(profile, "general"), "wallpaperconfig");
                var selected = Child(settings, "selectedwallpapers");
                if (selected == null || selected.Count == 0) continue;
                var entry = Child(selected, "Monitor0") ?? selected.Values.OfType<Dictionary<string, object>>().FirstOrDefault();
                object file;
                if (entry != null && entry.TryGetValue("file", out file) && !string.IsNullOrWhiteSpace(file as string))
                    return Resolve((string)file);
            }
            throw new IOException("Waiting for a wallpaper selection on the first display.");
        }

        internal static Wallpaper Resolve(string path)
        {
            path = Path.GetFullPath(path);
            string directory = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            string project = Path.Combine(directory, "project.json");
            string title = Path.GetFileNameWithoutExtension(path);
            string kind = "video";
            if (File.Exists(project))
            {
                var data = ReadJson(project);
                object value;
                if (data.TryGetValue("title", out value) && value is string) title = (string)value;
                kind = data.TryGetValue("type", out value) && value is string ? ((string)value).ToLowerInvariant() : "";
                if (kind == "video") path = VideoSource.Open(project).Video;
                else if (kind == "scene") path = Path.Combine(directory, "scene.pkg");
                else if (kind == "web") path = project;
                else throw new InvalidDataException("This project needs a Video, Scene or Web wallpaper.");
                if (!File.Exists(path)) path = project;
            }
            else path = VideoSource.Open(path).Video;

            var source = new FileInfo(path);
            string key = string.Join("|", path, source.Length, source.LastWriteTimeUtc.Ticks, File.GetLastWriteTimeUtc(project).Ticks);
            return new Wallpaper { Source = path, Project = project, Title = title, Kind = kind, Key = key };
        }
    }
}
