using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Afterglow
{
    internal sealed class Playback : Grid, IDisposable
    {
        private MediaElement media;
        internal event Action<string> Failed;

        internal Playback(VideoSource source, Preferences options, bool allowSound)
        {
            Background = Brushes.Black;
            ClipToBounds = true;
            if (source.Video == null)
            {
                Children.Add(new Landscape());
                return;
            }
            media = new MediaElement {
                LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
                Stretch = options.Fit ? Stretch.Uniform : Stretch.UniformToFill,
                IsMuted = !allowSound || !options.Sound
            };
            media.MediaEnded += OnEnded;
            media.MediaFailed += OnFailed;
            Children.Add(media);
            Loaded += delegate
            {
                if (media == null) return;
                media.Source = new Uri(source.Video, UriKind.Absolute);
                media.Play();
            };
        }

        private void OnEnded(object sender, RoutedEventArgs e)
        {
            media.Position = TimeSpan.Zero;
            media.Play();
        }

        private void OnFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Dispose();
            Children.Add(new Landscape());
            if (Failed != null) Failed("Windows could not play this video. Try an H.264 MP4.");
        }

        public void Dispose()
        {
            if (media == null) return;
            media.MediaEnded -= OnEnded;
            media.MediaFailed -= OnFailed;
            media.Close();
            Children.Remove(media);
            media = null;
        }
    }
}
