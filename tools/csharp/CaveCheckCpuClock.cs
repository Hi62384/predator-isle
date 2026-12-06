using System;
using System.Runtime.InteropServices;

namespace PredatorIsle.Checks;

/// <summary>Diagnostic CPU accounting for a blocking check's actual thread.
/// This never affects scheduling, numerical results or acceptance thresholds.</summary>
internal static class CaveCheckCpuClock
{
    [StructLayout(LayoutKind.Sequential)]private struct Timespec {internal long Seconds,Nanoseconds;}
    [StructLayout(LayoutKind.Sequential)]private struct FileTime {internal uint Low,High;internal ulong Ticks=>((ulong)High<<32)|Low;}
    [DllImport("libc",EntryPoint="clock_gettime")]private static extern int ClockGetTime(int clock,out Timespec value);
    [DllImport("kernel32.dll")]private static extern bool GetThreadTimes(IntPtr thread,out FileTime creation,out FileTime exit,out FileTime kernel,out FileTime user);
    internal static double Milliseconds()
    {
        try
        {
            if(OperatingSystem.IsLinux()&&ClockGetTime(3,out var value)==0)return value.Seconds*1000d+value.Nanoseconds/1_000_000d;
            if(OperatingSystem.IsWindows()&&GetThreadTimes(new IntPtr(-2),out _,out _,out var kernel,out var user))return (kernel.Ticks+user.Ticks)/10_000d;
        }
        catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        return -1;
    }
}
