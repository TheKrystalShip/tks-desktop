using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>Takes one picture after another of a part of the desktop, each of one size.</summary>
public interface IFilm : IDisposable
{
    /// <summary>What the area shows now. The picture is good until the next one is taken.</summary>
    Frame Take(Area area);
}

/// <summary>A film file being written.</summary>
public interface IClipWriter : IDisposable
{
    /// <summary>Adds a picture that shows from <paramref name="at"/> on, until the next.</summary>
    void Add(Frame frame, TimeSpan at);

    /// <summary>Writes the end. A file that was not finished is none.</summary>
    void Finish(TimeSpan length);
}

/// <summary>What came of a recording.</summary>
/// <param name="Length">How long it is: shorter than asked when what was recorded went away.</param>
/// <param name="Middle">The picture nearest its middle.</param>
internal sealed record ClipTaken(TimeSpan Length, int Frames, Frame Middle)
{
    /// <summary>
    /// Records an area for a time. A picture that took long to take leaves the next ones out, and each stands at the moment it was taken, so what moves never runs
    /// slower or faster than it did.
    /// </summary>
    /// <param name="area">Where the area is by now, or null once it is gone.</param>
    public static async Task<ClipTaken> OfAsync(IFilm film, IClipWriter writer, TimeSpan length, int perSecond, Func<Area?> area, TimeProvider clock, CancellationToken cancellationToken)
    {
        var start = clock.GetUtcNow();
        Frame? middle = null;
        var (frames, next) = (0, 0L);
        while (true)
        {
            var at = clock.GetUtcNow() - start;
            if (at >= length || area() is not { } now)
            {
                length = at < length ? at : length;
                break;
            }

            var frame = film.Take(now);
            writer.Add(frame, at);
            frames++;
            if (middle is null || at <= length / 2)
                middle = Copied(frame, middle);
            next = Math.Max(next + 1, (long)((clock.GetUtcNow() - start).TotalSeconds * perSecond));
            var wait = start + TimeSpan.FromSeconds((double)next / perSecond) - clock.GetUtcNow();
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, clock, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        writer.Finish(length);
        return new ClipTaken(length, frames, middle ?? new Frame(2, 2, new byte[16]));
    }

    private static Frame Copied(Frame from, Frame? into)
    {
        if (into is null || into.Width != from.Width || into.Height != from.Height)
            return new Frame(from.Width, from.Height, [.. from.Pixels]);
        from.Pixels.CopyTo(into.Pixels, 0);
        return into;
    }
}

/// <summary>A film of what <see cref="IDesktop.Capture"/> gives, made to a size.</summary>
internal sealed class PlainFilm(IDesktop desktop, int width, int height) : IFilm
{
    private readonly byte[] _pixels = new byte[width * height * 4];

    public Frame Take(Area area)
    {
        var shown = desktop.Capture(area);
        new Scaler(shown.Width, shown.Height, width, height).Scale(shown.Pixels, _pixels);
        return new Frame(width, height, _pixels);
    }

    public void Dispose()
    {
    }
}
