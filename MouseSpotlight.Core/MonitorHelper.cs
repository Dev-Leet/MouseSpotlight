using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class MonitorInfo
{
    public IntPtr Handle { get; set; }
    public RECT Bounds { get; set; }
    public int DpiX { get; set; } = 96;
    public int DpiY { get; set; } = 96;
    public string DeviceName { get; set; } = string.Empty;
}

public static class MonitorHelper
{
    public static List<MonitorInfo> GetAllMonitors()
    {
        var monitors = new List<MonitorInfo>();
        
        User32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMonitor, hdcMonitor, lprcMonitor, dwData) =>
        {
            var mi = new MONITORINFOEX { cbSize = (uint)Marshal.SizeOf<MONITORINFOEX>() };
            if (User32.GetMonitorInfo(hMonitor, ref mi))
            {
                User32.GetDpiForMonitor(hMonitor, 0, out uint dpiX, out uint dpiY);
                
                monitors.Add(new MonitorInfo
                {
                    Handle = hMonitor,
                    Bounds = mi.rcMonitor,
                    DpiX = (int)dpiX,
                    DpiY = (int)dpiY,
                    DeviceName = mi.szDevice
                });
            }
            return true;
        }, IntPtr.Zero);
        
        return monitors;
    }

    public static MonitorInfo? GetMonitorFromPoint(int x, int y)
    {
        var pt = new POINT { X = x, Y = y };
        var hMonitor = User32.MonitorFromPoint(pt, User32.MONITOR_DEFAULTTONEAREST);
        
        if (hMonitor == IntPtr.Zero) return null;
        
        var mi = new MONITORINFOEX { cbSize = (uint)Marshal.SizeOf<MONITORINFOEX>() };
        if (!User32.GetMonitorInfo(hMonitor, ref mi)) return null;
        
        User32.GetDpiForMonitor(hMonitor, 0, out uint dpiX, out uint dpiY);
        
        return new MonitorInfo
        {
            Handle = hMonitor,
            Bounds = mi.rcMonitor,
            DpiX = (int)dpiX,
            DpiY = (int)dpiY,
            DeviceName = mi.szDevice
        };
    }
}
