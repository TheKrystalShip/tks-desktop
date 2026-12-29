using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Desktop.Checks;

/// <summary>
/// What a trial needs of the signed-in session, the only one that sees its desktop. One port lends the agent's standard input and
/// output to whoever connects, one at a time: how a harness on another computer starts it. The port after it runs a script there and
/// answers what it wrote: how a trial sets the desktop up and looks at what was left.
/// </summary>
internal static class Serve
{
    private static readonly TimeSpan LongestScript = TimeSpan.FromSeconds(90);

    public static async Task<int> RunAsync(int port, string program)
    {
        await await Task.WhenAny(LendAsync(port, program), ScriptsAsync(port + 1, Path.GetDirectoryName(program)!));
        return 1;
    }

    private static async Task LendAsync(int port, string program)
    {
        var listener = Listen(port);
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            using var agent = Process.Start(new ProcessStartInfo(program, "agent") { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            // With nothing held back, since the trial reads it while the agent runs.
            await using var log = new FileStream(Path.Combine(Path.GetDirectoryName(program)!, "agent.log"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);
            var errors = agent.StandardError.BaseStream.CopyToAsync(log);
            var output = agent.StandardOutput.BaseStream.CopyToAsync(stream);
            await PumpAsync(stream, agent.StandardInput.BaseStream);
            agent.StandardInput.Close();
            if (!agent.WaitForExit(5000))
                agent.Kill();
            await Task.WhenAll(errors, output).ContinueWith(_ => { });
        }
    }

    // A script comes as the number of its bytes on a line, then the bytes. Its answer ends with the connection.
    private static async Task ScriptsAsync(int port, string folder)
    {
        var listener = Listen(port);
        var file = Path.Combine(folder, "script.ps1");
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            try
            {
                var length = 0;
                for (int digit; (digit = stream.ReadByte()) is >= '0' and <= '9';)
                    length = length * 10 + digit - '0';
                var script = new byte[length];
                await stream.ReadExactlyAsync(script);
                // Windows PowerShell reads a file as UTF-8 only with the mark at its start.
                await File.WriteAllBytesAsync(file, [.. Encoding.UTF8.Preamble, .. script]);
                await stream.WriteAsync(Encoding.UTF8.GetBytes(await AnswerAsync(file)));
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task<string> AnswerAsync(string file)
    {
        using var shell = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", file])
        {
            CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        })!;
        shell.StandardInput.Close();
        var (said, wrong) = (new StringBuilder(), new StringBuilder());
        shell.OutputDataReceived += (_, line) => Add(said, line.Data);
        shell.ErrorDataReceived += (_, line) => Add(wrong, line.Data);
        shell.BeginOutputReadLine();
        shell.BeginErrorReadLine();
        using var patience = new CancellationTokenSource(LongestScript);
        try
        {
            await shell.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            shell.Kill(entireProcessTree: true);
            Add(wrong, $"The script was ended after {LongestScript.TotalSeconds} seconds.");
        }

        lock (said)
            lock (wrong)
                return wrong.Length == 0 ? said.ToString() : $"{said}SCRIPT FAILED\n{wrong}";
    }

    private static void Add(StringBuilder text, string? line)
    {
        if (line is null)
            return;
        lock (text)
            text.Append(line).Append('\n');
    }

    private static TcpListener Listen(int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        return listener;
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
