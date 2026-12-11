using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Afterglow.Sync
{
    internal sealed class LoopStore
    {
        internal readonly string Folder, Movie;
        private readonly string state;

        internal LoopStore(string home)
        {
            Folder = Path.Combine(home, "Loops");
            Directory.CreateDirectory(Folder);
            Movie = Path.Combine(Folder, "Current.mp4");
            state = Path.Combine(home, "last-selection.txt");
        }

        internal bool IsCurrent(Wallpaper wallpaper)
        {
            return File.Exists(Movie) && File.Exists(state) &&
                File.ReadAllText(state) == Stamp(wallpaper);
        }

        private string Stamp(Wallpaper wallpaper)
        {
            var file = new FileInfo(Movie);
            return string.Join("|", wallpaper.Key, file.Length, file.LastWriteTimeUtc.Ticks);
        }

        internal void Prepare(string engine, Wallpaper wallpaper, CancellationToken cancel, Action<string> progress)
        {
            string temp = Path.Combine(Folder, "recording-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    bool copied = false;
                    if (wallpaper.Kind == "video" && (wallpaper.Source.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)
                        || wallpaper.Source.EndsWith(".m4v", StringComparison.OrdinalIgnoreCase)))
                    {
                        progress("Copying the original video");
                        using (var input = File.OpenRead(wallpaper.Source))
                            MovieTexture.Copy(input, output, input.Length, cancel);
                        copied = true;
                    }
                    else if (wallpaper.Kind == "scene")
                    {
                        progress("Checking the scene for a video background");
                        copied = MovieTexture.TryCopy(wallpaper.Source, output, cancel);
                    }
                    if (!copied)
                    {
                        progress("Recording a 15-second loop");
                        string path = wallpaper.Kind == "video" ? wallpaper.Source : wallpaper.Project;
                        RenderWindow.Record(engine, path, output, cancel);
                    }
                    Validate(output);
                }
                cancel.ThrowIfCancellationRequested();
                if (Wallpaper.Selected(engine).Key != wallpaper.Key) throw new OperationCanceledException();
                if (File.Exists(Movie)) File.Replace(temp, Movie, null);
                else File.Move(temp, Movie);
                File.WriteAllText(state, Stamp(wallpaper));
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // Require a complete movie header and media data before replacing the last good loop.
        private static void Validate(Stream stream)
        {
            stream.Position = 0;
            var reader = new BinaryReader(stream, Encoding.ASCII, true);
            bool header = false, data = false, type = false;
            while (stream.Position <= stream.Length - 8)
            {
                long offset = stream.Position;
                long length = (uint)IPAddress.NetworkToHostOrder(reader.ReadInt32());
                string name = Encoding.ASCII.GetString(reader.ReadBytes(4));
                if (length == 1) length = IPAddress.NetworkToHostOrder(reader.ReadInt64());
                else if (length == 0) length = stream.Length - offset;
                if (length < stream.Position - offset || length > stream.Length - offset)
                    throw new InvalidDataException("The MP4 file is incomplete.");
                if (name == "ftyp") type = true;
                if (name == "moov" && length > 32) header = true;
                if (name == "mdat" && length > 8) data = true;
                stream.Position = offset + length;
            }
            if (!type || !header || !data || stream.Position != stream.Length)
                throw new InvalidDataException("The wallpaper does not contain a complete MP4.");
        }
    }
}
