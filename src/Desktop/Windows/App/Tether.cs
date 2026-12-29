using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>A job object, which closes with its last handle and ends every program in it. What a program of the job starts is outside it.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class Tether : ITether
{
    private readonly nint _job;

    public Tether()
    {
        const uint killOnClose = 0x2000, silentBreakaway = 0x1000;
        const int extendedLimits = 9;
        _job = AppNative.CreateJobObjectW(0, 0);
        var limits = new AppNative.JobLimits { Flags = killOnClose | silentBreakaway };
        if (_job == 0 || AppNative.SetInformationJobObject(_job, extendedLimits, limits, (uint)Marshal.SizeOf<AppNative.JobLimits>()) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Start(Process process)
    {
        process.Start();
        if (AppNative.AssignProcessToJobObject(_job, process.Handle) != 0)
            return;
        var error = new Win32Exception(Marshal.GetLastPInvokeError());
        process.Kill();
        throw error;
    }

    public void EndAll() => AppNative.TerminateJobObject(_job, 0);

    public void Dispose() => Native.CloseHandle(_job);
}
