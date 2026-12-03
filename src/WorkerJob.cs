using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FlydigiKeyMapper;

static class WorkerJob
{
    // The worker retains the only job handle until it exits. Windows then
    // terminates any remaining descendants, including USBPcap capture and queries.
    static SafeFileHandle? lifetime;

    public static void ContainCurrentProcess()
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        try
        {
            const int extendedLimitInformation = 9;
            const int killOnJobClose = 0x2000;
            // JOBOBJECT_EXTENDED_LIMIT_INFORMATION layout on win-x64.
            var limits = new byte[144];
            BitConverter.GetBytes(killOnJobClose).CopyTo(limits, 16);
            if (job.IsInvalid ||
                !SetInformationJobObject(job, extendedLimitInformation, limits, limits.Length) ||
                !AssignProcessToJobObject(job, new IntPtr(-1)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            lifetime = job;
        }
        catch
        {
            job.Dispose();
            throw;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetInformationJobObject(SafeFileHandle job, int kind, byte[] limits, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
}
