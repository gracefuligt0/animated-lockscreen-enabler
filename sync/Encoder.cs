using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

namespace Afterglow.Sync
{
    internal static class Encoder
    {
        private const int Rate = 30;

        internal static bool Changed(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length - 3; i += 1012)
                if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2]) return true;
            return false;
        }

        // Works with the individual WinMD contracts supplied by Windows.
        internal static void Wait(IAsyncInfo operation, CancellationToken cancel)
        {
            while (operation.Status == AsyncStatus.Started)
            {
                if (cancel.WaitHandle.WaitOne(4))
                {
                    operation.Cancel();
                    cancel.ThrowIfCancellationRequested();
                }
            }
        }

        // Each call returns a fresh, tightly packed BGRA image owned by the encoder.
        internal static void Record(Stream output, int width, int height, int seconds,
            Func<byte[]> next, CancellationToken cancel)
        {
            var format = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)width, (uint)height);
            format.FrameRate.Numerator = Rate;
            format.FrameRate.Denominator = 1;
            var stream = new MediaStreamSource(new VideoStreamDescriptor(format)) {
                BufferTime = TimeSpan.Zero, CanSeek = false, Duration = TimeSpan.FromSeconds(seconds)
            };
            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
            profile.Audio = null;
            profile.Video.Width = (uint)width;
            profile.Video.Height = (uint)height;
            profile.Video.FrameRate.Numerator = Rate;
            profile.Video.FrameRate.Denominator = 1;
            profile.Video.Bitrate = (uint)Math.Max(4000000, width * height * 5);
            var clock = new Stopwatch();
            int frames = 0;
            Exception failure = null;
            bool moving = false;
            byte[] first = null;
            stream.Starting += (sender, args) => args.Request.SetActualStartPosition(TimeSpan.Zero);
            stream.SampleRequested += delegate(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
            {
                if (failure != null || cancel.IsCancellationRequested || clock.Elapsed.TotalSeconds >= seconds) return;
                try
                {
                    int wait = (int)(frames * 1000.0 / Rate - clock.ElapsedMilliseconds);
                    if (wait > 0) cancel.WaitHandle.WaitOne(wait);
                    cancel.ThrowIfCancellationRequested();
                    byte[] pixels = next();
                    if (pixels == null) throw new IOException("The wallpaper window stopped drawing.");
                    if (first == null) first = pixels;
                    if (!moving) moving = Changed(first, pixels);
                    if (!clock.IsRunning) clock.Start();
                    IBuffer buffer;
                    using (var writer = new DataWriter())
                    {
                        writer.WriteBytes(pixels);
                        buffer = writer.DetachBuffer();
                    }
                    var sample = MediaStreamSample.CreateFromBuffer(buffer, clock.Elapsed);
                    sample.Duration = TimeSpan.FromSeconds(1.0 / Rate);
                    args.Request.Sample = sample;
                    frames++;
                }
                catch (Exception error) { failure = error; }
            };

            using (var sink = new InMemoryRandomAccessStream())
            {
                var encoder = new MediaTranscoder { HardwareAccelerationEnabled = true };
                var operation = encoder.PrepareMediaStreamSourceTranscodeAsync(stream, sink, profile);
                Wait(operation, cancel);
                var prepare = operation.GetResults();
                if (!prepare.CanTranscode) throw new IOException("The Windows H.264 encoder is unavailable. " + prepare.FailureReason);
                var transcode = prepare.TranscodeAsync();
                Wait(transcode, cancel);
                transcode.GetResults();
                if (failure != null) throw new IOException("Could not record the wallpaper window.", failure);
                cancel.ThrowIfCancellationRequested();
                if (!moving || frames < 3) throw new IOException("The wallpaper was still. Check Wallpaper Engine playback and try again.");
                if (sink.Size == 0) throw new IOException("The encoder produced an empty movie.");
                sink.Seek(0);
                using (var reader = new DataReader(sink))
                {
                    ulong remaining = sink.Size;
                    while (remaining > 0)
                    {
                        var load = reader.LoadAsync((uint)Math.Min(remaining, 1024 * 1024));
                        Wait(load, cancel);
                        var block = new byte[load.GetResults()];
                        if (block.Length == 0) throw new EndOfStreamException();
                        reader.ReadBytes(block);
                        output.Write(block, 0, block.Length);
                        remaining -= (uint)block.Length;
                    }
                }
            }
        }
    }
}
