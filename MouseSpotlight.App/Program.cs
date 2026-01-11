// VALIDATION CHECKLIST:
// 1. Launch app - overlay appears with transparent spotlight hole at cursor
// 2. Move mouse - spotlight follows smoothly with no lag
// 3. Press Ctrl+Alt+M to toggle. Press Ctrl+Alt+Esc to emergency disable
// 4. Open fullscreen game/video - overlay suspends on that monitor
// 5. Screen capture (OBS/Teams) - overlay visible in capture
// 6. Task Manager - CPU usage <1% idle

using System;
using System.Windows;
using System.Windows.Threading;
using MouseSpotlight.Core;

namespace MouseSpotlight.App;

public class Program
{
    [STAThread]
    public static void Main()
    {
        try
        {
            DpiHelper.SetProcessDpiAwareness();
            Logger.Log("Application started");

            var app = new Application();
            var dispatcher = Dispatcher.CurrentDispatcher;
            OverlayController? controller = null;

            app.Startup += (s, e) =>
            {
                controller = new OverlayController(dispatcher);
                controller.Activate();
            };

            app.Exit += (s, e) =>
            {
                controller?.Dispose();
                Logger.Log("Application exiting");
            };

            app.Run();
        }
        catch (Exception ex)
        {
            Logger.Log($"Fatal error: {ex}");
            throw;
        }
    }
}
