using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Afterglow
{
    internal sealed class Preferences
    {
        public string Source { get; set; }
        public bool Fit { get; set; }
        public bool Sound { get; set; }

        internal static readonly string FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Afterglow", "settings.json");

        internal static Preferences Read(string file)
        {
            if (!File.Exists(file)) return new Preferences();
            try
            {
                return new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(file))
                    ?? new Preferences();
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException ||
                      ex is ArgumentException || ex is InvalidOperationException)) throw;
                return new Preferences();
            }
        }

        internal void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
                if (!File.Exists(file))
                {
                    try { File.Move(temp, file); return; }
                    catch (IOException) { if (!File.Exists(file)) throw; }
                }
                File.Replace(temp, file, null);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
