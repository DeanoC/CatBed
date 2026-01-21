using System;
using System.IO;

internal static class Logger
{
    public static bool DiagnosticsEnabled { get; set; } = true;

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CatBed",
        "CatBed.log");

    public static void Log(string message)
    {
        try
        {
            var folder = Path.GetDirectoryName(LogPath);
            if (folder != null)
            {
                Directory.CreateDirectory(folder);
            }

            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}";
            File.AppendAllText(LogPath, line);
        }
        catch
        {
        }
    }

    public static void LogDiagnostic(string message)
    {
        if (!DiagnosticsEnabled)
        {
            return;
        }

        Log(message);
    }
}
