#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal sealed partial class SequencerViewModel
{
    internal string McpDraftVersion => $"{_session}:{_editVersion}:{_baseRevision}";

    internal void StageMcpDocument(SequencerDocument document)
    {
        if (IsBusy || AnyRunning) throw new InvalidOperationException("Wait for idle sequencer operations and stop playback in the UI before staging.");
        VektorSequencerProtocol.Validate(document, IsConnected ? Capabilities :
            document.Expanded ? SequencerCapabilities.Expanded : SequencerCapabilities.Light);
        Document = document;
        SaveEdit(); // Local workspace persistence and UI notification only; never a device action.
    }
}
#endif
