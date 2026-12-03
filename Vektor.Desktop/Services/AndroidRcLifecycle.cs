namespace Vektor.Desktop.Services;

/// <summary>Android activity pause signal for controls that send live commands.</summary>
public static class AndroidRcLifecycle
{
    public static event Action? Paused;
    public static void NotifyPaused() => Paused?.Invoke();
}
