using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class FullscreenWatcher : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly HashSet<IntPtr> _fullscreenMonitors = new();
    private bool _disposed;

    public event EventHandler<IntPtr>? FullscreenDetected;
    public event EventHandler<IntPtr>? FullscreenEnded;

    public FullscreenWatcher(Dispatcher dispatcher)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += CheckFullscreen;
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    private void CheckFullscreen(object? sender, EventArgs e)
    {
        var fgWindow = User32.GetForegroundWindow();
        if (fgWindow == IntPtr.Zero) return;

        if (!User32.GetWindowRect(fgWindow, out var rect)) return;

        var monitors = MonitorHelper.GetAllMonitors();
        var currentFullscreen = new HashSet<IntPtr>();

        foreach (var monitor in monitors)
        {
            if (rect.Left <= monitor.Bounds.Left && rect.Top <= monitor.Bounds.Top &&
                rect.Right >= monitor.Bounds.Right && rect.Bottom >= monitor.Bounds.Bottom)
            {
                var style = User32.GetWindowLongPtr(fgWindow, User32.GWLP_EXSTYLE);
                if ((style.ToInt64() & User32.WS_EX_TOPMOST) != 0)
                {
                    currentFullscreen.Add(monitor.Handle);
                    
                    if (!_fullscreenMonitors.Contains(monitor.Handle))
                    {
                        FullscreenDetected?.Invoke(this, monitor.Handle);
                    }
                }
            }
        }

        foreach (var monitor in _fullscreenMonitors.ToList())
        {
            if (!currentFullscreen.Contains(monitor))
            {
                FullscreenEnded?.Invoke(this, monitor);
                _fullscreenMonitors.Remove(monitor);
            }
        }

        foreach (var monitor in currentFullscreen)
        {
            _fullscreenMonitors.Add(monitor);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _timer.Stop();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
