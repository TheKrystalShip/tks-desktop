using System.Globalization;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

// What the app draws itself and no page of it: the bubble and the outline of a recording. `../draw.mjs` asks, a line for each, and is answered with one.
//
//   agents                                                                              id=r,g,b of every service that may answer
//   bubble <size> <r,g,b> <pose> <faded> <mark> <talking> <level> <records> <avatar>    its pixels: blue, green, red and alpha, premultiplied, in base64; the avatar is a file, or -
//   outline <x,y,w,h> <width>x<height> <opened 0..1>                                    the line's box, how dark the rest is, and the parts of the line along its top and along its left
while (Console.ReadLine() is { } line)
{
    var said = line.Split(' ', 10);
    Console.WriteLine(said[0] switch
    {
        "agents" => string.Join(' ', Catalog.Online.Select(a => $"{a.Id}={a.Colour.R},{a.Colour.G},{a.Colour.B}")),
        "bubble" => Bubble(said),
        "outline" => Outline(said),
        _ => throw new FormatException(line),
    });
}

static string Bubble(string[] said)
{
    var (size, colour, level) = (int.Parse(said[1], CultureInfo.InvariantCulture), Numbers(said[2]), double.Parse(said[7], CultureInfo.InvariantCulture));
    var pose = Enum.Parse<AvatarPose>(said[3], ignoreCase: true);
    var model = new SpeakingPresence();
    model.Start(reduced: false);
    model.Mute(said[4] == "true");
    model.DrawBack(said[6] == "true");
    // Long enough for it to have come in and taken the pose, and for a voice to be in the middle of a word.
    for (var i = 0; i < 180; i++)
        model.Step(1 / 60.0, level * (0.7 + 0.3 * Math.Sin(i / 5.0)));
    var pixels = new byte[size * size * 4];
    var avatar = said[9] == "-" ? null : Avatar.In(said[9]) ?? throw new FileNotFoundException(said[9]);
    new BubblePainter().Paint(model.State, size, ((byte)colour[0], (byte)colour[1], (byte)colour[2]), pixels, said[5] == "true", avatar?.At(pose, 0, still: false), said[8] == "true" ? new RecordingDot(1, 0) : default);
    return Convert.ToBase64String(pixels);
}

static string Outline(string[] said)
{
    var (at, room) = (Numbers(said[1]), said[2].Split('x').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray());
    var opened = double.Parse(said[3], CultureInfo.InvariantCulture);
    var line = OutlineShape.Opening(OutlineShape.Round(new Area(at[0], at[1], at[2], at[3]), new Area(0, 0, room[0], room[1]), 1), opened, 1);
    return string.Create(CultureInfo.InvariantCulture, $"{line.X},{line.Y},{line.Width},{line.Height} {OutlineShape.DarkAt(opened):0.###} {Parts(line.Width)} {Parts(line.Height)}");

    static string Parts(int length) => string.Join(';', OutlineShape.Along(length, 1).Select(p => $"{p.From},{p.To}"));
}

static int[] Numbers(string text) => [.. text.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture))];
