using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RacingGame.Session;

/// <summary>Waits against Stopwatch deadlines without relying on coarse Windows Sleep rounding.</summary>
internal sealed class MonotonicDeadlineWaiter : IDisposable
{
    private const uint HighResolution = 2;
    private const uint SynchronizeAndModify = 0x00100002;
    private readonly SafeWaitHandle? _timer;

    public MonotonicDeadlineWaiter()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            nint handle = CreateWaitableTimerExW(0, 0, HighResolution, SynchronizeAndModify);
            if (handle != 0) _timer = new SafeWaitHandle(handle, ownsHandle: true);
        }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>Remaining time under which the wait spins instead of sleeping on the timer (about 0.7 ms).</summary>
    private static readonly long SpinMargin = Stopwatch.Frequency * 7 / 10000;

    public void WaitUntil(long deadline)
    {
        long remaining = deadline - Stopwatch.GetTimestamp() - SpinMargin;
        if (remaining <= 0)
        {
            while (Stopwatch.GetTimestamp() < deadline) Thread.SpinWait(8);
            return;
        }
        if (_timer is { IsInvalid: false, IsClosed: false })
        {
            long dueTime = -Math.Max(1, (long)Math.Ceiling(remaining * (TimeSpan.TicksPerSecond / (double)Stopwatch.Frequency)));
            if (SetWaitableTimer(_timer, in dueTime, 0, 0, 0, false))
                WaitForSingleObject(_timer.DangerousGetHandle(), uint.MaxValue);
        }

        while (Stopwatch.GetTimestamp() < deadline) Thread.SpinWait(8);
    }

    public void Dispose() => _timer?.Dispose();

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period,
        nint callback, nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint WaitForSingleObject(nint handle, uint milliseconds);
}
