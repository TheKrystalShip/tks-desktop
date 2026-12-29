using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>Films the screen into the same memory over and over: a large window is some twenty megabytes a picture. It comes from the graphics card, and where that gives nothing, off the screen.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class ScreenFilm : IFilm
{
    private ScreenCopy? _copy;
    private Bitmap? _bitmap;
    private Area _last;
    private readonly byte[] _taken, _made;
    private readonly Scaler _scaler;
    private readonly Frame _frame;

    public ScreenFilm(Area area, int width, int height)
    {
        _copy = ScreenCopy.Of(area);
        (_taken, _made) = (new byte[area.Width * area.Height * 4], new byte[width * height * 4]);
        (_scaler, _frame) = (new Scaler(area.Width, area.Height, width, height), new Frame(width, height, _made));
        // Windows wakes a sleeping program every 16 ms otherwise, which is half a picture's time.
        Native.timeBeginPeriod(1);
    }

    public Frame Take(Area area)
    {
        if (_copy is not null)
        {
            // A window that moved is somewhere else on a screen that may not have changed since.
            var moved = _last != default && area != _last;
            _last = area;
            if (_copy.Take(area, _taken) is { } changed && (changed || !moved))
            {
                if (changed)
                    _scaler.Scale(_taken, _made);
                return _frame;
            }

            _copy.Dispose();
            _copy = null;
        }

        _bitmap ??= new Bitmap(area.Width, area.Height);
        _bitmap.TakeScreen(area.X, area.Y);
        _bitmap.Pixels.CopyTo(_taken);
        _scaler.Scale(_taken, _made);
        return _frame;
    }

    public void Dispose()
    {
        Native.timeEndPeriod(1);
        _copy?.Dispose();
        _bitmap?.Dispose();
    }
}
