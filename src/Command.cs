using System;
using System.Globalization;

namespace Afterglow
{
    internal enum Mode { Ignore, Settings, Fullscreen, Preview }

    internal struct Command
    {
        internal Mode Mode;
        internal IntPtr Parent;

        internal static Command Parse(string[] args)
        {
            if (args.Length == 0) return new Command { Mode = Mode.Settings };
            string[] parts = args[0].Trim().ToLowerInvariant().Split(new[] { ':' }, 2);
            string flag = parts[0].TrimStart('/', '-');
            string value = parts.Length == 2 ? parts[1] : args.Length > 1 ? args[1] : "";
            long handle;
            if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out handle) ||
                (IntPtr.Size == 4 && handle > uint.MaxValue)) handle = 0;
            IntPtr parent = IntPtr.Size == 4 ? new IntPtr(unchecked((int)handle)) : new IntPtr(handle);
            switch (flag)
            {
                case "c": return new Command { Mode = Mode.Settings, Parent = parent };
                case "s": return new Command { Mode = Mode.Fullscreen };
                case "p": return new Command { Mode = parent == IntPtr.Zero ? Mode.Ignore : Mode.Preview, Parent = parent };
                default: return new Command { Mode = Mode.Ignore };
            }
        }
    }
}
