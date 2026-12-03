#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Services.Mcp;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private McpDesktopHost? _mcpHost;
    internal IReadOnlyList<Services.SignalTelemetrySample> CaptureMcpPropulsionSignals() => _signals.Snapshot();
    internal object CaptureMcpPropulsionContext() => new
    {
        configuredFamily = ConfiguredPropulsion?.ToString(), workspaceFamily = PropulsionWorkspaceFamily?.ToString(),
        bootReported = _bootPropulsionReported, bootFamily = _bootPropulsion?.ToString(), bootAzipodLayout = _bootAziLayout,
        PropulsionBootStatus, PropulsionRebootRequired
    };

    private void InitializeMcp()
    {
        Settings.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName != nameof(Settings.McpEnabled)) return;
            if (Settings.McpEnabled)
            {
                try
                {
                    _mcpHost = new McpDesktopHost(this);
                    ReportStatus("MCP enabled for local AI clients. Review drafts in Parameters or Router before writing.");
                }
                catch (Exception error)
                {
                    Settings.McpEnabled = false;
                    ReportStatus($"MCP could not start: {error.Message}");
                }
            }
            else
            {
                _mcpHost?.Dispose();
                _mcpHost = null;
                ReportStatus("MCP disabled.");
            }
            OnPropertyChanged(nameof(WindowTitle));
        };
    }
}
#endif
