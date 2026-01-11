using System;
using System.IO;

namespace MouseSpotlight.Core;

public static class Logger
{
    private static readonly string LogPath;
    private static readonly object LockObj = new();

    static Logger()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var logDir = Path.Combine(appData, "MouseSpotlight");
        Directory.CreateDirectory(logDir);
        LogPath = Path.Combine(logDir, "logs.txt");
    }

    public static void Log(string message)
    {
        try
        {
            lock (LockObj)
            {
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}\n");
            }
        }
        catch { }
    }

    public static void LogError(string message, int errorCode)
    {
        Log($"ERROR: {message} (Win32Error: {errorCode})");
    }
}
