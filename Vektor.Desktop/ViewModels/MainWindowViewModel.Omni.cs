using Vektor.Desktop.Models;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    internal Dictionary<string,double>? ReadOmniDraft()
    {
        var values = new Dictionary<string,double>();
        foreach(var name in OmniGeometry.DraftNames)
        {
            if(VspParameters.ConfirmedValue(name) is not double v || !double.IsFinite(v)) return null;
            values[name]=v;
        }
        return values;
    }
    internal double? ReadOmniTelemetry(string key) => IsVehicleReady && IsOmniWorkspace && _signals.TryGet(key,out var sample) ? sample.Value : null;
    internal bool CanApplyOmni => IsOmniWorkspace && SupportsOmni && !PropulsionRebootRequired &&
        VspParameters.ConfirmedValue("OMNI_CONF")==1 && CanWriteVspParameter() && !VspParameters.HasPendingWrites && !AzipodDraftSaving && Parameters.PendingWriteCount == 0;

    private void RefreshOmniNavigationSummary()
    {
        if(!IsOmniWorkspace){VesselPreview.OmniNavigationSummary="—";return;}
        var draft=ReadOmniDraft();
        if(draft is null || !IsVehicleReady){VesselPreview.OmniNavigationSummary="Awaiting confirmed OMNI+ parameters";return;}
        var cap=OmniGeometry.Capacity(draft);
        var armed=ReadOmniTelemetry("OMNI_ARM");
        VesselPreview.OmniNavigationSummary=$"{OmniGeometry.Enables.Count(n=>draft[n]==1)}/4 drives enabled · {(armed is null?"Arming telemetry unavailable":armed==1?"Armed":"Disarmed")}\n{Routing.OmniRouteReadiness(true)}\nNominal / configured DP limits: Surge {cap.Surge:F2} / {draft[OmniGeometry.Limits[0]]:F2} · Sway {cap.Sway:F2} / {draft[OmniGeometry.Limits[1]]:F2} · Yaw {cap.Yaw:F2} / {draft[OmniGeometry.Limits[2]]:F2}";
    }
    private void ValidateRawOmniWrite(string name,double value)
    {
        if(!SupportsOmni)return;
        var omniSpecific=name.StartsWith("OMNI",StringComparison.Ordinal);
        var omniSelected=IsOmniWorkspace || ConfiguredPropulsion==PropulsionFamily.Omni;
        var familySelection=name=="MAIN_PROP_TYPE" && (value==2 || omniSelected);
        if(!omniSpecific && !familySelection && !(omniSelected && OmniGeometry.DraftNames.Contains(name)))return;
        if(OmniGeometry.Enables.Contains(name) && value==0)return; // always permit disabling through the normal guarded write path
        if(OmniGeometry.Enables.Contains(name))
        {
            if(Parameters.IsBulkImporting)throw new InvalidOperationException("OMNI+: enable drives separately after calibration and bench verification, not during parameter import.");
            if(value!=1)throw new InvalidOperationException("OMNI+: drive enable must be 0 or 1.");
            return;
        }
        if(OmniGeometry.Enables.Any(n=>!_parameterService.TryGet(n,out var p)||p.Value!=0))
            throw new InvalidOperationException("OMNI+: disable all four drives and refresh parameters before changing configuration.");
        if(omniSpecific && !OmniGeometry.ValidParameter(name,value))throw new InvalidOperationException("OMNI+: invalid parameter value.");
    }
    internal async Task ApplyOmniDraftAsync(IReadOnlyDictionary<string,double> baseline,IReadOnlyDictionary<string,double> draft,(int Generation,bool Offline) session)
    {
        if(!OmniGeometry.Valid(draft)) throw new InvalidOperationException("Invalid geometry or motor settings. Check the four forces, lever arms and calibration.");
        var live=ReadOmniDraft();
        if(!CanApplyOmni || session!=VesselLayoutSession || live is null || baseline.Any(p=>!live.TryGetValue(p.Key,out var v)||v!=p.Value))
            throw new InvalidOperationException("Vehicle or confirmed parameters changed. Reload before applying.");
        var changed=OmniGeometry.DraftNames.Where(n=>draft[n]!=baseline[n]).ToArray();
        // Never change physical geometry/calibration while any drive is enabled.
        if(changed.Any(n=>!OmniGeometry.Enables.Contains(n)) && OmniGeometry.Enables.Any(n=>live[n]!=0))
            throw new InvalidOperationException("Disable all four drives before changing geometry or calibration.");
        // Never mix an enable operation with calibration. This requires a second explicit
        // edit/apply after the calibration is verified, rather than silently re-enabling drives.
        if(changed.Any(n=>OmniGeometry.Enables.Contains(n)&&draft[n]!=0) && changed.Any(n=>!OmniGeometry.Enables.Contains(n)))
            throw new InvalidOperationException("Apply geometry and calibration with drives disabled first. Enable in a separate draft after bench verification.");
        await WriteOmniValuesAsync(changed.OrderBy(n=>OmniGeometry.Enables.Contains(n)?(draft[n]==0?0:2):1)
            .Select(n=>new KeyValuePair<string,double>(n,draft[n])),session);
    }
    internal async Task DisableOmniDrivesAsync((int Generation,bool Offline) session)
    {
        if(!CanApplyOmni || session!=VesselLayoutSession) throw new InvalidOperationException("Vehicle unavailable for OMNI+ writes.");
        await WriteOmniValuesAsync(OmniGeometry.Enables.Select(n=>new KeyValuePair<string,double>(n,0)),session);
    }
    private async Task WriteOmniValuesAsync(IEnumerable<KeyValuePair<string,double>> values,(int Generation,bool Offline) session)
    {
        _updatingVesselLayout=true; // existing exclusion for specialist writes
        var applied=new List<string>();
        try
        {
            foreach(var pair in values)
            {
                if(session!=VesselLayoutSession || !IsOmniWorkspace || !CanWritePropulsionParameter()) throw new InvalidOperationException("Vehicle session changed.");
                if(!OmniGeometry.Enables.Contains(pair.Key) && OmniGeometry.Enables.Any(n=>VspParameters.ConfirmedValue(n)!=0))
                    throw new InvalidOperationException("A drive enable changed during the operation; stop and reload.");
                if(VspParameters.ConfirmedValue(pair.Key)==pair.Value) continue;
                VspParameters.Receive(await WritePropulsionParameterAsync(pair.Key,pair.Value));
                applied.Add(pair.Key);
            }
        }
        catch(Exception e)
        {
            throw new IOException($"Write interrupted. Verified: {(applied.Count==0?"none":string.Join(", ",applied))}. A failed write may have reached the device; reload and check all values. {e.Message}",e);
        }
        finally { _updatingVesselLayout=false; }
    }
}
