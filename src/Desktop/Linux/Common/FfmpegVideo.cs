using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>Writes films with ffmpeg, a program of its own that is given the pictures one after another.</summary>
internal sealed class FfmpegVideo : IVideo
{
    public IClipWriter Begin(string path, int width, int height, int perSecond)
    {
        // Every program plays H.264 of this kind, and the start of the file says what is in it, so that a chat can play it before it has all.
        var start = new ProcessStartInfo("ffmpeg")
        {
            RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true,
            ArgumentList =
            {
                "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgr0", "-video_size", $"{width}x{height}", "-framerate", perSecond.ToString(CultureInfo.InvariantCulture),
                "-i", "pipe:0", "-an", "-c:v", "libx264", "-preset", "veryfast", "-crf", "21", "-pix_fmt", "yuv420p", "-movflags", "+faststart", path,
            },
        };
        try
        {
            return new Writer(Process.Start(start) ?? throw new Win32Exception("it did not start"), perSecond);
        }
        catch (Win32Exception)
        {
            throw new PlatformNotSupportedException("A video needs the program ffmpeg, which is not on this computer.");
        }
    }

    private sealed class Writer : IClipWriter
    {
        private readonly Process _ffmpeg;
        private readonly int _perSecond;
        private readonly Task<string> _said;
        private byte[]? _last;
        private long _written;

        public Writer(Process ffmpeg, int perSecond)
        {
            (_ffmpeg, _perSecond) = (ffmpeg, perSecond);
            _said = ffmpeg.StandardError.ReadToEndAsync();
            _ = ffmpeg.StandardOutput.ReadToEndAsync();
        }

        // The file has as many pictures a second as it says, so one that shows longer is written again.
        public void Add(Frame frame, TimeSpan at)
        {
            Until(at);
            if (_last is null || _last.Length != frame.Pixels.Length)
                _last = new byte[frame.Pixels.Length];
            frame.Pixels.CopyTo(_last, 0);
        }

        public void Finish(TimeSpan length)
        {
            Until(length);
            _ffmpeg.StandardInput.Close();
            if (!_ffmpeg.WaitForExit(TimeSpan.FromSeconds(60)) || _ffmpeg.ExitCode != 0)
                throw new PlatformNotSupportedException($"ffmpeg did not write the video: {(_said.IsCompleted ? _said.Result.Trim() : "it did not end")}.");
        }

        private void Until(TimeSpan at)
        {
            if (_last is null)
                return;
            try
            {
                for (var due = Math.Max(1, (long)Math.Round(at.TotalSeconds * _perSecond)); _written < due; _written++)
                    _ffmpeg.StandardInput.BaseStream.Write(_last);
            }
            catch (IOException)
            {
                throw new PlatformNotSupportedException($"ffmpeg did not write the video: {(_said.Wait(TimeSpan.FromSeconds(2)) ? _said.Result.Trim() : "it went away")}.");
            }
        }

        public void Dispose()
        {
            if (!_ffmpeg.HasExited)
                _ffmpeg.Kill();
            _ffmpeg.Dispose();
        }
    }
}
