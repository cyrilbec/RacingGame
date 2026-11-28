using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RacingGame.Controls.DirectInput;

internal static class WindowsWheelPlatform
{
    private const uint GetRoot = 2;

    public static nint GetOwnedTopLevelWindow(nint window)
    {
        // The editor's embedded child HWND is not a valid cooperative window for this process.
        if (window == 0) return 0;
        nint root = GetAncestor(window, GetRoot);
        return root != 0 && GetWindowThreadProcessId(root, out uint process) != 0 && process == (uint)Environment.ProcessId
            ? root : 0;
    }

    public static bool IsForeground(nint window) => window != 0 && GetForegroundWindow() == window;

    internal sealed class CadenceTimer : WaitHandle
    {
        private const uint HighResolution = 2;
        private const uint SynchronizeAndModify = 0x00100002;
        private static readonly long SpinMargin = Stopwatch.Frequency / 5000;

        public CadenceTimer()
        {
            if (OperatingSystem.IsWindows())
                SafeWaitHandle = new SafeWaitHandle(CreateWaitableTimerExW(0, 0, HighResolution, SynchronizeAndModify), ownsHandle: true);
        }

        public void WaitForNext(ref long deadline, long interval)
        {
            deadline += interval;
            long now = Stopwatch.GetTimestamp();
            // Skip elapsed periods while keeping the phase of the next deadline.
            if (deadline < now) deadline += (now - deadline) / interval * interval;
            long sleep = deadline - now - SpinMargin;
            if (sleep > 0) Wait(sleep);
            while (Stopwatch.GetTimestamp() < deadline) Thread.SpinWait(8);
        }

        private void Wait(long clockTicks)
        {
            long relativeDueTime = -(long)Math.Ceiling(clockTicks * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency));
            if (!SafeWaitHandle.IsInvalid && SetWaitableTimer(SafeWaitHandle, in relativeDueTime, 0, 0, 0, false))
                WaitOne(20);
            else
                Thread.Sleep(Math.Max(1, (int)(clockTicks * 1000 / Stopwatch.Frequency)));
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period, nint callback, nint argument,
        [MarshalAs(UnmanagedType.Bool)] bool resume);
}
