namespace Vektor.Desktop.Services;

/// <summary>
/// Centralizes touch-first UI decisions so Android behavior is not scattered across views.
/// VEKTOR_TOUCH_UI=1 can be used on desktop to exercise the Android/touch layout without an emulator.
/// </summary>
public static class UiPlatform
{
    public const string TouchUiEnvironmentVariable = "VEKTOR_TOUCH_UI";

    public static bool IsAndroid => OperatingSystem.IsAndroid();

    public static bool IsTouchFirst
    {
        get
        {
            if (IsAndroid || OperatingSystem.IsBrowser()) return true;
            var value = Environment.GetEnvironmentVariable(TouchUiEnvironmentVariable);
            return string.Equals(value, "1", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool IsNarrowTouch(double width) => IsTouchFirst && width > 0 && width < 760;
}
