using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Afterglow.Sync
{
    // Some scenes store their entire background as a single MP4 texture.
    internal static class MovieTexture
    {
        internal static bool TryCopy(string package, Stream output, CancellationToken cancel)
        {
            if (!package.EndsWith(".pkg", StringComparison.OrdinalIgnoreCase)) return false;
            using (var file = File.OpenRead(package))
            using (var reader = new BinaryReader(file))
            {
                try
                {
                    if (!ReadString(reader).StartsWith("PKGV", StringComparison.Ordinal)) return false;
                    int count = reader.ReadInt32();
                    if (count < 1 || count > 100000) return false;
                    long offset = -1;
                    int length = 0;
                    for (int i = 0; i < count; i++)
                    {
                        string name = ReadString(reader);
                        int start = reader.ReadInt32();
                        int size = reader.ReadInt32();
                        if (!name.EndsWith(".tex", StringComparison.OrdinalIgnoreCase)) continue;
                        if (offset >= 0 || start < 0 || size < 120) return false;
                        offset = start;
                        length = size;
                    }
                    if (offset < 0 || file.Position + offset + length > file.Length) return false;
                    file.Position += offset;
                    var header = reader.ReadBytes(112);
                    if (Encoding.ASCII.GetString(header, 0, 8) != "TEXV0005") return false;
                    // A video payload must occupy the entire remainder of the texture.
                    for (int i = 12; i < header.Length - 8; i++)
                    {
                        if (header[i] != 'f' || Encoding.ASCII.GetString(header, i, 4) != "ftyp") continue;
                        int payload = length - (i - 4);
                        if (BitConverter.ToInt32(header, i - 8) != payload) return false;
                        file.Position += i - 4 - header.Length;
                        Copy(file, output, payload, cancel);
                        return true;
                    }
                }
                catch (EndOfStreamException) { if (output.Position != 0) throw; }
                catch (InvalidDataException) { if (output.Position != 0) throw; }
                return false;
            }
        }

        private static string ReadString(BinaryReader reader)
        {
            int size = reader.ReadInt32();
            if (size < 1 || size > 4096) throw new InvalidDataException();
            return Encoding.UTF8.GetString(reader.ReadBytes(size));
        }

        internal static void Copy(Stream input, Stream output, long remaining, CancellationToken cancel)
        {
            var buffer = new byte[1024 * 1024];
            while (remaining > 0)
            {
                cancel.ThrowIfCancellationRequested();
                int n = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
                if (n == 0) throw new EndOfStreamException();
                output.Write(buffer, 0, n);
                remaining -= n;
            }
        }
    }
}
