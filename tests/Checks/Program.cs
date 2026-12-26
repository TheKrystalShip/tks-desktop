using System.Text;

using Desktop.Checks;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Screen;

// desktop-checks <folder>: works real programs through the agent's own hands and writes what came of each check to
// <folder>/checks.txt, with the pictures the model would have seen. run.sh does what has to come from outside.
if (args is ["serve", var port, var program])
    return await Serve.RunAsync(int.Parse(port), program);

if (args is ["names", var into, .. var programs])
    return await Names.RunAsync(into, programs);

if (args is ["moments", var written, .. var steps])
    return await Moments.RunAsync(written, steps);

// What the model is told of the computer beside a person's message, as it is now.
if (args is ["computer"])
{
    Console.OutputEncoding = Encoding.UTF8;
    Console.WriteLine(ComputerState.Of(Platform.Here().Desktop).Beside());
    return 0;
}

using var bench = new Bench(args[0]) { Only = args.Length > 1 ? string.Join(' ', args[1..]) : null };
await (OperatingSystem.IsWindows() ? WindowsChecks.RunAsync(bench) : LinuxChecks.RunAsync(bench));
return bench.Failed;
