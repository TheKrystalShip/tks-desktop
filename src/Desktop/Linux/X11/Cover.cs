using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The part of the screen the bubble covers. X keeps no window out of a picture of the screen, so the bubble steps aside for the
/// moment one is taken for the model, and where two pictures are only compared its place is not counted.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class Cover
{
    // Long enough for the compositor, or for the programs under the bubble, to draw what it covered.
    private static readonly TimeSpan Redrawn = TimeSpan.FromMilliseconds(60);

    private readonly Lock _gate = new();
    private nint _window;
    private bool _blended;
    private Area _area;

    /// <summary>Where the bubble is now, or an empty area.</summary>
    public Area Area { get { lock (_gate) return _area; } }

    /// <summary>
    /// The bubble's own thread draws it at <paramref name="area"/>, or hides it when that is empty, while no picture is taken.
    /// <paramref name="blended"/> says whether a compositor blends the window with what is under it.
    /// </summary>
    public void Put(nint window, Area area, bool blended, Action how)
    {
        lock (_gate)
        {
            (_window, _area, _blended) = (window, area, blended);
            how();
        }
    }

    /// <summary>Takes a picture without the bubble, which its thread draws again right after.</summary>
    public T Without<T>(nint display, Area of, Func<T> take)
    {
        lock (_gate)
        {
            if (_area.Within(of).IsEmpty)
                return take();
            // A compositor may let a window that goes fade away over many frames, so there the bubble stays and is cleared to
            // nothing. With none, only taking it away uncovers what is under it.
            if (_blended)
                X.XClearWindow(display, _window);
            else
                X.XUnmapWindow(display, _window);
            X.XSync(display, 0);
            Thread.Sleep(Redrawn);
            try
            {
                return take();
            }
            finally
            {
                if (!_blended)
                    X.XMapRaised(display, _window);
                X.XSync(display, 0);
            }
        }
    }
}
