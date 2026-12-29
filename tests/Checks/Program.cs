using Desktop.Checks;

using TheKrystalShip.Desktop;

// desktop-checks <folder>: works real programs through the agent's own hands and writes what came of each check to
// <folder>/checks.txt, with the pictures the model would have seen. run.sh does what has to come from outside.
if (args is ["serve", var port, var program])
    return await Serve.RunAsync(int.Parse(port), program);

if (args is ["names", var into, .. var programs])
    return await Names.RunAsync(into, programs);

if (args is ["moments", var written, .. var steps])
    return await Moments.RunAsync(written, steps);

using var bench = new Bench(args[0]) { Only = args.Length > 1 ? string.Join(' ', args[1..]) : null };
await EveryDesktop.RunAsync(bench, bench.Desktop.Name switch
{
    "Windows" => WindowsChecks.Machine,
    "X11" => X11Checks.Machine,
    var other => throw new NotSupportedException($"There is no test machine of {other}."),
});
bench.Ended();
return bench.Failed;
