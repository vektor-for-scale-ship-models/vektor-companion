using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed class OmniLivePreview : UserControl
{
    public static readonly StyledProperty<VesselPreviewViewModel?> VesselModelProperty = AvaloniaProperty.Register<OmniLivePreview,VesselPreviewViewModel?>(nameof(VesselModel));
    public static readonly StyledProperty<bool> IsVerticalProperty = AvaloniaProperty.Register<OmniLivePreview,bool>(nameof(IsVertical));
    public static readonly StyledProperty<bool> Rotate180Property = AvaloniaProperty.Register<OmniLivePreview,bool>(nameof(Rotate180));
    public VesselPreviewViewModel? VesselModel {get=>GetValue(VesselModelProperty);set=>SetValue(VesselModelProperty,value);}
    public bool IsVertical {get=>GetValue(IsVerticalProperty);set=>SetValue(IsVerticalProperty,value);}
    public bool Rotate180 {get=>GetValue(Rotate180Property);set=>SetValue(Rotate180Property,value);}
    private readonly OmniGeometryCanvas _canvas=new(){Width=240,Height=300,ShowAxes=false,ShowArms=false,IsHitTestVisible=false};
    private readonly TextBlock _unavailable=new(){Text="OMNI+ · awaiting confirmed geometry",TextWrapping=TextWrapping.Wrap,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Center,VerticalAlignment=Avalonia.Layout.VerticalAlignment.Center};
    private double _angle=double.NaN;
    private readonly LayoutTransformControl _orientation;
    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    private readonly ApplicationSettingsStore _settings=new();
    private ApplicationSettingsStore.OmniPresentationSettings _presentation=new();
    private Dictionary<string,double> _offline=OmniGeometry.Barge();
    public OmniLivePreview()
    {
        _orientation=new LayoutTransformControl{Child=_canvas};
        var host=new Grid();host.Children.Add(new Viewbox{Child=_orientation,Stretch=Stretch.Uniform});host.Children.Add(_unavailable);Content=host;
        _timer.Tick+=(_,_)=>Refresh();
        AttachedToVisualTree+=(_,_)=>{PresentationChanged();ApplicationSettingsStore.OmniPresentationChanged+=PresentationChanged;Refresh();_timer.Start();};
        DetachedFromVisualTree+=(_,_)=>{_timer.Stop();ApplicationSettingsStore.OmniPresentationChanged-=PresentationChanged;};
    }
    private void PresentationChanged(){_presentation=_settings.LoadOmniPresentation();_offline=_settings.LoadOmniOfflineDraft();Refresh();}
    private void Refresh()
    {
        if(!IsEffectivelyVisible)return;
        var model=VesselModel;
        var draft=model?.OmniGeometryProvider?.Invoke();
        var known=draft is not null||model?.OmniOfflineProvider?.Invoke()==true;
        _canvas.IsVisible=known;_unavailable.IsVisible=!known;
        _canvas.Draft=draft??_offline;
        _canvas.Commands=Enumerable.Range(0,4).Select(i=>OmniGeometry.Command(draft,i,model?.OmniPulseProvider?.Invoke(i))).ToArray();
        _canvas.HullLength=_presentation.Length;_canvas.HullBeam=_presentation.Beam;_canvas.Boat=_presentation.Kind==1;
        // The shared vessel widget and DP map expect bow-right as the default.
        var angle=(IsVertical?0:90)+(Rotate180?180:0);
        if(_angle!=angle){_angle=angle;_orientation.LayoutTransform=new RotateTransform(angle);}
        _canvas.InvalidateVisual();
    }
}
