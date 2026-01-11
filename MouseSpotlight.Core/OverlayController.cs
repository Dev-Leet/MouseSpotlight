using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class OverlayController : IDisposable
{
    private readonly List<OverlayWindow> _overlayWindows = new();
    private CursorTracker? _cursorTracker;
    private HotkeyManager? _hotkeyManager;
    private FullscreenWatcher? _fullscreenWatcher;
    private DispatcherTimer? _emergencyCheckTimer;
    private readonly HashSet<IntPtr> _suspendedMonitors = new();
    private bool _isActive;
    private bool _disposed;
    private readonly Dispatcher _dispatcher;

    public bool IsActive => _isActive;

    public OverlayController(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        StartEmergencyEscapeMonitoring();
        Logger.Log("OverlayController initialized");
    }

    private void StartEmergencyEscapeMonitoring()
    {
        _emergencyCheckTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _emergencyCheckTimer.Tick += CheckEmergencyEscape;
        _emergencyCheckTimer.Start();
    }

    private void CheckEmergencyEscape(object? sender, EventArgs e)
    {
        if (!_isActive) return;

        bool ctrlPressed = (User32.GetAsyncKeyState(User32.VK_CONTROL) & 0x8000) != 0;
        bool altPressed = (User32.GetAsyncKeyState(User32.VK_MENU) & 0x8000) != 0;
        bool escPressed = (User32.GetAsyncKeyState(User32.VK_ESCAPE) & 0x8000) != 0;

        if (ctrlPressed && altPressed && escPressed)
        {
            Logger.Log("Emergency escape triggered (Ctrl+Alt+Esc)");
            Deactivate();
        }
    }

    public void Activate()
    {
        if (_isActive || _disposed) return;

        _dispatcher.Invoke(() =>
        {
            try
            {
                var monitors = MonitorHelper.GetAllMonitors();
                Logger.Log($"Creating overlays for {monitors.Count} monitor(s)");

                foreach (var monitor in monitors)
                {
                    var overlay = new OverlayWindow(monitor);
                    overlay.Show();
                    _overlayWindows.Add(overlay);
                }

                if (_overlayWindows.Count > 0)
                {
                    _hotkeyManager = new HotkeyManager();
                    _hotkeyManager.HotkeyPressed += OnHotkeyPressed;
                    try
                    {
                        _hotkeyManager.Register(_overlayWindows[0], User32.MOD_CONTROL | User32.MOD_ALT, User32.VK_M);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log($"Hotkey registration failed: {ex.Message}");
                    }
                }

                _cursorTracker = new CursorTracker(_dispatcher);
                _cursorTracker.CursorMoved += OnCursorMoved;
                _cursorTracker.StartTracking();

                _fullscreenWatcher = new FullscreenWatcher(_dispatcher);
                _fullscreenWatcher.FullscreenDetected += OnFullscreenDetected;
                _fullscreenWatcher.FullscreenEnded += OnFullscreenEnded;
                _fullscreenWatcher.Start();

                var initialPos = _cursorTracker.GetCurrentCursorPosition();
                UpdateAllOverlays(initialPos.X, initialPos.Y);

                _isActive = true;
                Logger.Log("Overlay activated");
            }
            catch (Exception ex)
            {
                Logger.Log($"Activation failed: {ex.Message}");
                Deactivate();
            }
        });
    }

    public void Deactivate()
    {
        if (!_isActive || _disposed) return;

        _dispatcher.Invoke(() =>
        {
            try
            {
                _fullscreenWatcher?.Stop();
                _fullscreenWatcher?.Dispose();
                _fullscreenWatcher = null;

                _cursorTracker?.StopTracking();
                _cursorTracker?.Dispose();
                _cursorTracker = null;

                _hotkeyManager?.Dispose();
                _hotkeyManager = null;

                foreach (var overlay in _overlayWindows)
                {
                    overlay.Close();
                }
                _overlayWindows.Clear();
                _suspendedMonitors.Clear();

                _isActive = false;
                Logger.Log("Overlay deactivated");
            }
            catch (Exception ex)
            {
                Logger.Log($"Deactivation error: {ex.Message}");
            }
        });
    }

    public void Toggle()
    {
        if (_isActive)
            Deactivate();
        else
            Activate();
    }

    private void OnHotkeyPressed(object? sender, EventArgs e)
    {
        Logger.Log("Hotkey toggle triggered");
        Toggle();
    }

    private void OnFullscreenDetected(object? sender, IntPtr monitorHandle)
    {
        _suspendedMonitors.Add(monitorHandle);
        var overlay = _overlayWindows.FirstOrDefault(o => o.MonitorHandle == monitorHandle);
        overlay?.Hide();
        Logger.Log($"Fullscreen detected on monitor {monitorHandle:X}");
    }

    private void OnFullscreenEnded(object? sender, IntPtr monitorHandle)
    {
        _suspendedMonitors.Remove(monitorHandle);
        var overlay = _overlayWindows.FirstOrDefault(o => o.MonitorHandle == monitorHandle);
        overlay?.Show();
        Logger.Log($"Fullscreen ended on monitor {monitorHandle:X}");
    }

    private void OnCursorMoved(object? sender, Point position)
    {
        UpdateAllOverlays(position.X, position.Y);
    }

    private void UpdateAllOverlays(int x, int y)
    {
        foreach (var overlay in _overlayWindows)
        {
            if (!_suspendedMonitors.Contains(overlay.MonitorHandle))
            {
                overlay.UpdateCursorPosition(x, y);
            }
        }
    }

    public void SetSpotlightRadius(int radius)
    {
        _dispatcher.BeginInvoke(() =>
        {
            foreach (var overlay in _overlayWindows)
            {
                overlay.SetSpotlightRadius(radius);
            }
        });
    }

    public void SetFeatherWidth(int width)
    {
        _dispatcher.BeginInvoke(() =>
        {
            foreach (var overlay in _overlayWindows)
            {
                overlay.SetFeatherWidth(width);
            }
        });
    }

    public void SetDimOpacity(float opacity)
    {
        _dispatcher.BeginInvoke(() =>
        {
            foreach (var overlay in _overlayWindows)
            {
                overlay.SetDimOpacity(opacity);
            }
        });
    }

    public void Dispose()
    {
        if (_disposed) return;

        _emergencyCheckTimer?.Stop();
        _emergencyCheckTimer = null;

        Deactivate();
        _disposed = true;
        Logger.Log("OverlayController disposed");
        GC.SuppressFinalize(this);
    }
}
