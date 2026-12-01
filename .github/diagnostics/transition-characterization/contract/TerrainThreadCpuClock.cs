using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace PredatorIsle.Terrain;

/// <summary>
/// Optional diagnostic clock for CPU consumed by the calling thread. Elapsed
/// stage time can include suspension and native waits; this clock does not.
/// CPU consumed by a synchronous GC on this thread is included.
/// Unsupported platforms retain ordinary elapsed telemetry and return -1.
/// </summary>
internal static class TerrainThreadCpuClock
{
    private static readonly bool Linux64=OperatingSystem.IsLinux()&&IntPtr.Size==8;
    private static readonly bool Windows=OperatingSystem.IsWindows();
    private static int failed;
    internal static string Source=>Volatile.Read(ref failed)!=0?"unavailable":
        Linux64?"clock_gettime(CLOCK_THREAD_CPUTIME_ID)":Windows?"GetThreadTimes(user+kernel)":"unsupported";

    // Keep the ABI explicit: Linux time_t/long fields are 64-bit on the
    // supported 64-bit process. Do not assume that layout on a 32-bit host.
    [StructLayout(LayoutKind.Sequential)]
    private struct LinuxTime { internal long Seconds,Nanoseconds; }
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsTime { internal uint Low,High; }
    [DllImport("libc",EntryPoint="clock_gettime")]
    private static extern int ClockGetTime(int clock,out LinuxTime value);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(IntPtr thread,out WindowsTime created,out WindowsTime exited,
        out WindowsTime kernel,out WindowsTime user);

    /// <returns>Calling-thread CPU time in TimeSpan ticks, or -1 if unavailable.</returns>
    internal static long ReadTicks()
    {
        if(Volatile.Read(ref failed)!=0)return -1;
        try
        {
            if(Linux64)
            {
                const int ClockThreadCpuTimeId=3;
                if(ClockGetTime(ClockThreadCpuTimeId,out var value)==0)
                    return value.Seconds*TimeSpan.TicksPerSecond+value.Nanoseconds/100;
            }
            else if(Windows)
            {
                if(GetThreadTimes(GetCurrentThread(),out _,out _,out var kernel,out var user))
                    return (long)(((ulong)kernel.High<<32)|kernel.Low)+
                        (long)(((ulong)user.High<<32)|user.Low);
            }
            else return -1;
        }
        catch(DllNotFoundException){}
        catch(EntryPointNotFoundException){}
        Volatile.Write(ref failed,1);
        return -1;
    }
}
