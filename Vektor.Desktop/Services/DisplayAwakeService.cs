using System.Runtime.InteropServices;

namespace Vektor.Desktop.Services;

public static class DisplayAwakeService
{
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;
    private static bool _active;

    public static bool IsSupported => OperatingSystem.IsWindows();

    public static void Update(string mode, bool connected)
    {
        var shouldStayAwake = mode == "Always" || (mode == "Connected" && connected);
        if (_active == shouldStayAwake) return;
        _active = shouldStayAwake;
        Apply(shouldStayAwake);
    }

    public static void Release()
    {
        if (!_active) return;
        _active = false;
        Apply(false);
    }

    private static void Apply(bool enabled)
    {
        if (!OperatingSystem.IsWindows()) return;
        _ = SetThreadExecutionState(enabled
            ? EsContinuous | EsSystemRequired | EsDisplayRequired
            : EsContinuous);
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint esFlags);
}
