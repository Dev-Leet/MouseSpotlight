using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class HotkeyManager : IDisposable
{
    private const int HOTKEY_ID = 9000;
    private IntPtr _hwnd;
    private HwndSource? _source;
    private bool _registered;

    public event EventHandler? HotkeyPressed;

    public void Register(Window window, uint modifiers, uint virtualKey)
    {
        if (_registered) return;

        var helper = new WindowInteropHelper(window);
        _hwnd = helper.Handle;

        _source = HwndSource.FromHwnd(_hwnd);
        if (_source != null)
        {
            _source.AddHook(WndProc);
        }

        if (!User32.RegisterHotKey(_hwnd, HOTKEY_ID, modifiers | User32.MOD_NOREPEAT, virtualKey))
        {
            int error = Marshal.GetLastWin32Error();
            Logger.LogError($"Failed to register hotkey Ctrl+Alt+M", error);
            return;
        }

        _registered = true;
        Logger.Log("Hotkey Ctrl+Alt+M registered successfully");
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == User32.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registered && _hwnd != IntPtr.Zero)
        {
            User32.UnregisterHotKey(_hwnd, HOTKEY_ID);
            _registered = false;
        }

        if (_source != null)
        {
            _source.RemoveHook(WndProc);
            _source = null;
        }

        GC.SuppressFinalize(this);
    }
}
