using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class CursorTracker : IDisposable
{
    private IntPtr _hookId = IntPtr.Zero;
    private User32.LowLevelMouseProc? _hookProc;
    private bool _isTracking;
    private readonly Dispatcher _dispatcher;
    private Point _lastReportedPosition;
    private readonly object _lockObj = new();
    private bool _renderPending;

    public event EventHandler<Point>? CursorMoved;

    public CursorTracker(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public void StartTracking()
    {
        if (_isTracking) return;

        _hookProc = HookCallback;
        _hookId = User32.SetWindowsHookEx(
            User32.WH_MOUSE_LL,
            _hookProc,
            User32.GetModuleHandle(null),
            0);

        if (_hookId == IntPtr.Zero)
            throw new InvalidOperationException("Failed to install mouse hook");

        _isTracking = true;
    }

    public void StopTracking()
    {
        if (!_isTracking) return;

        if (_hookId != IntPtr.Zero)
        {
            User32.UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        _isTracking = false;
    }

    public Point GetCurrentCursorPosition()
    {
        User32.GetCursorPos(out var pt);
        return new Point(pt.X, pt.Y);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam == (IntPtr)User32.WM_MOUSEMOVE)
        {
            var hookStruct = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var newPos = new Point(hookStruct.pt.X, hookStruct.pt.Y);

            bool shouldInvoke = false;
            lock (_lockObj)
            {
                if (newPos.X != _lastReportedPosition.X || newPos.Y != _lastReportedPosition.Y)
                {
                    _lastReportedPosition = newPos;
                    if (!_renderPending)
                    {
                        _renderPending = true;
                        shouldInvoke = true;
                    }
                }
            }

            if (shouldInvoke)
            {
                _dispatcher.BeginInvoke(() =>
                {
                    lock (_lockObj)
                    {
                        _renderPending = false;
                    }
                    CursorMoved?.Invoke(this, _lastReportedPosition);
                }, DispatcherPriority.Render);
            }
        }

        return User32.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        StopTracking();
        GC.SuppressFinalize(this);
    }
}

public readonly struct Point
{
    public int X { get; }
    public int Y { get; }

    public Point(int x, int y)
    {
        X = x;
        Y = y;
    }
}
