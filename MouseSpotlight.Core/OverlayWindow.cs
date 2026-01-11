using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class OverlayWindow : Window
{
    private IntPtr _hwnd;
    private Direct2DRenderer? _renderer;
    private int _currentCursorX;
    private int _currentCursorY;
    private bool _disposed;
    private readonly MonitorInfo _monitor;

    public IntPtr MonitorHandle => _monitor.Handle;

    public OverlayWindow(MonitorInfo monitor)
    {
        _monitor = monitor;
        
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = true;

        Left = _monitor.Bounds.Left;
        Top = _monitor.Bounds.Top;
        Width = _monitor.Bounds.Width;
        Height = _monitor.Bounds.Height;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        _hwnd = helper.Handle;

        var currentStyle = User32.GetWindowLongPtr(_hwnd, User32.GWLP_EXSTYLE);
        if (currentStyle == IntPtr.Zero)
        {
            Logger.LogError("GetWindowLongPtr failed", Marshal.GetLastWin32Error());
        }

        var newStyle = new IntPtr(currentStyle.ToInt64() | User32.WS_EX_LAYERED | 
            User32.WS_EX_TRANSPARENT | User32.WS_EX_TOPMOST | 
            User32.WS_EX_TOOLWINDOW | User32.WS_EX_NOACTIVATE);
        
        if (User32.SetWindowLongPtr(_hwnd, User32.GWLP_EXSTYLE, newStyle) == IntPtr.Zero)
        {
            Logger.LogError("SetWindowLongPtr failed", Marshal.GetLastWin32Error());
        }

        try
        {
            _renderer = new Direct2DRenderer((int)Width, (int)Height);
            var initialPos = new Point((int)Width / 2, (int)Height / 2);
            UpdateCursorPosition((int)initialPos.X, (int)initialPos.Y);
        }
        catch (Exception ex)
        {
            Logger.Log($"Renderer initialization failed: {ex.Message}");
        }
    }

    public void UpdateCursorPosition(int x, int y)
    {
        if (_disposed || !Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => UpdateCursorPosition(x, y));
            return;
        }

        _currentCursorX = x - _monitor.Bounds.Left;
        _currentCursorY = y - _monitor.Bounds.Top;
        RenderOverlay();
    }

    public void SetSpotlightRadius(int radius)
    {
        if (_renderer != null)
        {
            _renderer.SpotlightRadius = radius;
            RenderOverlay();
        }
    }

    public void SetFeatherWidth(int width)
    {
        if (_renderer != null)
        {
            _renderer.FeatherWidth = width;
            RenderOverlay();
        }
    }

    public void SetDimOpacity(float opacity)
    {
        if (_renderer != null)
        {
            _renderer.DimOpacity = opacity;
            RenderOverlay();
        }
    }

    private void RenderOverlay()
    {
        if (_renderer == null || _hwnd == IntPtr.Zero || _disposed) return;

        _renderer.Render(_currentCursorX, _currentCursorY, out var hdcSrc);
        if (hdcSrc == IntPtr.Zero) return;

        var size = new System.Drawing.Size((int)Width, (int)Height);
        var pointSource = new POINT { X = 0, Y = 0 };
        var pointDest = new POINT { X = (int)Left, Y = (int)Top };
        var blend = new BLENDFUNCTION
        {
            BlendOp = User32.AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = User32.AC_SRC_ALPHA
        };

        if (!User32.UpdateLayeredWindow(_hwnd, IntPtr.Zero, ref pointDest, ref size, 
            hdcSrc, ref pointSource, 0, ref blend, User32.ULW_ALPHA))
        {
            Logger.LogError("UpdateLayeredWindow failed", Marshal.GetLastWin32Error());
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _disposed = true;
        _renderer?.Dispose();
        base.OnClosed(e);
    }
}
