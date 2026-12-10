using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Afterglow
{
    internal sealed class VideoSource
    {
        private static readonly HashSet<string> Extensions = new HashSet<string>(
            new[] { ".mp4", ".m4v", ".wmv", ".avi", ".mov" }, StringComparer.OrdinalIgnoreCase);

        internal readonly string Video;
        internal readonly string Title;
        internal readonly string Kind;

        private VideoSource(string video, string title, string kind)
        {
            Video = video;
            Title = title;
            Kind = kind;
        }

        internal static VideoSource Open(string source)
        {
            if (string.IsNullOrEmpty(source))
                return new VideoSource(null, "Violet hour", "Built-in landscape");

            string path = Path.GetFullPath(source);
            if (Directory.Exists(path)) path = Path.Combine(path, "project.json");
            if (!File.Exists(path)) throw new FileNotFoundException("The selected source could not be found.");
            if (!string.Equals(Path.GetFileName(path), "project.json", StringComparison.OrdinalIgnoreCase))
                return new VideoSource(CheckVideo(path), Path.GetFileNameWithoutExtension(path), "Local video");

            if (new FileInfo(path).Length > 2 * 1024 * 1024)
                throw new InvalidDataException("The project file is too large.");
            var project = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
            object type, file, title;
            if (project == null || !project.TryGetValue("type", out type) ||
                !string.Equals(type as string, "video", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a Wallpaper Engine project with the Video type.");
            if (!project.TryGetValue("file", out file) || string.IsNullOrWhiteSpace(file as string))
                throw new InvalidDataException("This project does not name a video file.");

            string root = Path.GetDirectoryName(path) + Path.DirectorySeparatorChar;
            string relative = (string)file;
            if (Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
                throw new InvalidDataException("The video must be inside the project folder.");
            string video = Path.GetFullPath(Path.Combine(root, relative));
            if (!video.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The video must be inside the project folder.");
            return new VideoSource(CheckVideo(video),
                project.TryGetValue("title", out title) && !string.IsNullOrWhiteSpace(title as string)
                    ? (string)title : Path.GetFileNameWithoutExtension(video), "Wallpaper Engine video");
        }

        private static string CheckVideo(string path)
        {
            if (!Extensions.Contains(Path.GetExtension(path)))
                throw new InvalidDataException("Choose an MP4, M4V, WMV, AVI or MOV video.");
            if (!File.Exists(path)) throw new FileNotFoundException("The project's video file is missing.");
            return path;
        }
    }
}
