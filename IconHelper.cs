using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

internal static class IconHelper
{
    public static Icon LoadAppIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "catbed.png");
            if (!File.Exists(path))
            {
                return SystemIcons.Application;
            }

            using var bitmap = new Bitmap(path);
            var hIcon = bitmap.GetHicon();
            try
            {
                using var icon = Icon.FromHandle(hIcon);
                return (Icon)icon.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
