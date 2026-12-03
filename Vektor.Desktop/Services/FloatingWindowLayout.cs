using Avalonia;
using Avalonia.Controls;

namespace Vektor.Desktop.Services;

/// <summary>Shared, opt-in placement for the three independent desktop monitor windows.</summary>
public static class FloatingWindowLayout
{
    public static void Attach(Window window, string key, ApplicationSettingsStore store)
    {
        if (store.LoadRememberFloatingWindows() && store.LoadWindowPlacement(key) is { } saved)
        {
            window.Width = Math.Max(window.MinWidth, saved.Width);
            window.Height = Math.Max(window.MinHeight, saved.Height);
            // Restore a position only if a portion of the window is visible on a
            // currently connected screen. Moving a laptop to another monitor must
            // not strand a control window off-screen.
            if (saved.HasPosition)
            {
                try
                {
                    if (window.Screens.All.Any(screen =>
                        saved.X < screen.WorkingArea.Right - 80 &&
                        saved.Y < screen.WorkingArea.Bottom - 60 &&
                        saved.X + window.Width > screen.WorkingArea.X + 80 &&
                        saved.Y + window.Height > screen.WorkingArea.Y + 60))
                    {
                        window.Position = new PixelPoint(saved.X, saved.Y);
                        window.WindowStartupLocation = WindowStartupLocation.Manual;
                    }
                }
                catch (InvalidOperationException)
                {
                    // Screen information may not be available until a platform
                    // creates the native window. Keep the safe centered position.
                }
            }
        }

        window.Closed += (_, _) =>
        {
            if (!store.LoadRememberFloatingWindows() || window.WindowState != WindowState.Normal) return;
            try
            {
                store.SaveWindowPlacement(key, new ApplicationSettingsStore.StoredWindowPlacement
                {
                    Width = Math.Clamp(window.Bounds.Width, window.MinWidth, 3840),
                    Height = Math.Clamp(window.Bounds.Height, window.MinHeight, 2160),
                    X = window.Position.X, Y = window.Position.Y, HasPosition = true
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A failed UI-layout save must never interrupt RC override release.
            }
        };
    }
}
