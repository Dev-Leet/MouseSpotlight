using System;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public static class DpiHelper
{
    public static void SetProcessDpiAwareness()
    {
        try
        {
            User32.SetProcessDpiAwarenessContext(
                (IntPtr)User32.DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        }
        catch
        {
            // Fallback handled by manifest or older APIs if needed, but we target Win10+
        }
    }
}
