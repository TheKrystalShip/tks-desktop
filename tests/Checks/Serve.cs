using System.Diagnostics;

namespace Desktop.Checks;

/// <summary>
/// Runs the agent in the signed-in session and lends its standard input and output to whoever connects to a port of this
/// machine, one at a time: how a harness on another computer starts it for a trial.
/// </summary>
internal static class Serve
{
    public static async Task<int> RunAsync(int port, string program)
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
        listener.Start();
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            using var agent = Process.Start(new ProcessStartInfo(program, "agent") { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            await using var log = File.Create(Path.Combine(Path.GetDirectoryName(program)!, "agent.log"));
            var errors = agent.StandardError.BaseStream.CopyToAsync(log);
            var output = agent.StandardOutput.BaseStream.CopyToAsync(stream);
            await PumpAsync(stream, agent.StandardInput.BaseStream);
            agent.StandardInput.Close();
            if (!agent.WaitForExit(5000))
                agent.Kill();
            await Task.WhenAll(errors, output).ContinueWith(_ => { });
        }
    }

    // Each message goes on as it comes: the process's input is buffered otherwise.
    private static async Task PumpAsync(Stream from, Stream to)
    {
        var buffer = new byte[65536];
        try
        {
            for (int read; (read = await from.ReadAsync(buffer)) > 0;)
            {
                await to.WriteAsync(buffer.AsMemory(0, read));
                await to.FlushAsync();
            }
        }
        catch (IOException)
        {
        }
    }
}
