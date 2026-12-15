using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Services;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Views;

public sealed partial class OmniView : UserControl
{
    private Dictionary<string,double> _draft=OmniGeometry.Barge();
    private Dictionary<string,double>? _baseline;
    private (int Generation,bool Offline)? _session;
    private MainWindowViewModel? _model;
    private bool _editing,_busy,_refreshing;
    private IPointer? _previewResizePointer;
    private double _previewResizeStartY, _previewResizeStartHeight;
    private (int Kind,decimal Length,decimal Beam,bool Axes,bool Arms) _presentation=(0,1.6m,1m,true,true);
    private readonly ApplicationSettingsStore _settings=new();
    private Dictionary<string,double> _offline=OmniGeometry.Barge();
    private Grid? _overlayParent,_overlayHost;
    private readonly NumericUpDown[,] _geometryFields=new NumericUpDown[4,3];
    private readonly TextBlock[] _commandText=new TextBlock[4];
    private readonly OmniCommandBar[] _commandBars=new OmniCommandBar[4];
    private readonly TextBlock[] _cardOutput=new TextBlock[4], _cardGeometry=new TextBlock[4], _cardState=new TextBlock[4];
    private readonly Button[] _driveButtons=new Button[4];
    private readonly Border[] _cards=new Border[4];
    private readonly Dictionary<string,NumericUpDown> _fields=new();
    private readonly Dictionary<string,TextBlock> _labels=new();
    private readonly Dictionary<string,NumericUpDown> _shared=new();
    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    private int Index=>Math.Clamp(DriveChoice.SelectedIndex,0,3);
    public OmniView()
    {
        InitializeComponent();
        var saved=_settings.LoadOmniPresentation();
        _presentation=(saved.Kind==1?1:0,(decimal)Math.Clamp(saved.Length,.1,10000),(decimal)Math.Clamp(saved.Beam,.1,10000),saved.Axes,saved.Arms);
        _offline=_settings.LoadOmniOfflineDraft();
        SetPreviewHeight(saved.PreviewHeight);
        for(var col=0;col<4;col++) AddGeometryCell(new TextBlock{Text=new[]{UiLanguage.ResourceText("OmniDrive"),"X (cm)","Y (cm)","F"}[col]},0,col);
        for(var row=0;row<4;row++)
        {
            var index=row;var selector=new Button{Content=OmniGeometry.Names[row]};selector.Classes.Add("compact");selector.Click+=(_,_)=>DriveChoice.SelectedIndex=index;_driveButtons[row]=selector;AddGeometryCell(selector,row+1,0);
            for(var col=0;col<3;col++)
            {
                var field=col;var number=new NumericUpDown{Minimum=col==2?0:-1000000,Maximum=col==2?100000000:1000000,Increment=col==2?.1m:1m,FormatString=col==2?"F2":"F0"};
                _geometryFields[row,col]=number;AddGeometryCell(number,row+1,col+1);
                number.ValueChanged+=(_,_)=>{if(_refreshing||!_editing||_busy||number.Value is not decimal value)return;_draft[OmniGeometry.Key(index,new[]{"X","Y","F"}[field])]=(double)value/(field<2?100:1);RefreshCanvas();};
            }
        }
        for(var i=0;i<4;i++)
        {
            var title=new TextBlock{Text=OmniGeometry.Names[i],FontSize=19,FontWeight=FontWeight.SemiBold};
            title.Classes.Add("section-title");
            var axis=new TextBlock{Text=i<2?"0° · longitudinal":"90° · transverse"};axis.Classes.Add("muted");
            _cardOutput[i]=new TextBlock{FontSize=19,FontFamily=new FontFamily("Consolas"),FontWeight=FontWeight.SemiBold,Text="—"};
            _cardGeometry[i]=new TextBlock{TextWrapping=TextWrapping.Wrap};
            _cardState[i]=new TextBlock{TextWrapping=TextWrapping.Wrap};_cardState[i].Classes.Add("muted");
            var heading=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto"),ColumnSpacing=8};
            heading.Children.Add(title);Grid.SetColumn(_cardOutput[i],1);heading.Children.Add(_cardOutput[i]);
            _commandText[i]=new TextBlock{Text="—",TextWrapping=TextWrapping.Wrap};
            _commandBars[i]=new OmniCommandBar{Height=18};
            var stack=new StackPanel{Spacing=8};
            foreach(var child in new Control[]{heading,axis,_commandText[i],_commandBars[i],_cardGeometry[i],_cardState[i]})stack.Children.Add(child);
            var card=new Border{Child=stack,Padding=new Thickness(14,12),CornerRadius=new CornerRadius(5)};
            card.Classes.Add("panel");Grid.SetColumn(card,i%2);Grid.SetRow(card,i/2);DriveCards.Children.Add(card);_cards[i]=card;
        }
        LiveCanvas.ShowArms=false;
        LiveCanvas.Selected=-1;
        ReverseDirection.IsCheckedChanged+=(_,_)=>{if(!_refreshing&&_editing&&!_busy){_draft[OmniGeometry.Key(Index,"SIGN")]=ReverseDirection.IsChecked==true?-1:1;RefreshCanvas();}};
        AddField(Fields,_fields,"MID","Neutral (µs)",1001,1999,1,"F0");
        AddField(Fields,_fields,"MAX","Maximum output (%)",.1m,100,5,"F1");
        AddField(Fields,_fields,"SLEW","Slew (%/s)",.1m,10000,10,"F1");
        AddField(SharedFields,_shared,"OMNI_DB","Pilot deadband (µs)",0,250,1,"F0");
        AddField(SharedFields,_shared,"THR_TEL_HZ","Telemetry (Hz)",0,50,1,"F0");
        foreach(var name in OmniGeometry.Limits) AddField(SharedFields,_shared,name,name,0,100000000,.1m,"F2");
        DriveChoice.SelectionChanged+=(_,_)=>RefreshInspector();
        DriveEnable.IsCheckedChanged+=(_,_)=>{if(!_refreshing&&_editing&&!_busy){_draft[OmniGeometry.Key(Index,"ENABLE")]=DriveEnable.IsChecked==true?1:0;RefreshCanvas();}};
        HullChoice.SelectionChanged+=(_,_)=>RefreshCanvas();
        HullLength.ValueChanged+=(_,_)=>RefreshCanvas();HullBeam.ValueChanged+=(_,_)=>RefreshCanvas();
        Axes.IsCheckedChanged+=(_,_)=>RefreshCanvas();Arms.IsCheckedChanged+=(_,_)=>RefreshCanvas();
        GeometryCanvas.SelectedDrive+=i=>DriveChoice.SelectedIndex=i;
        GeometryCanvas.Moved+=(i,x,y)=>{if(!_editing||_busy)return;_draft[OmniGeometry.Key(i,"X")]=x;_draft[OmniGeometry.Key(i,"Y")]=y;RefreshInspector();};
        _timer.Tick+=(_,_)=>RefreshFromModel();
        AttachedToVisualTree+=(_,_)=>{ReloadSaved();ApplicationSettingsStore.OmniPresentationChanged+=ReloadSaved;RefreshFromModel();_timer.Start();};
        DetachedFromVisualTree+=(_,_)=>{ApplicationSettingsStore.OmniPresentationChanged-=ReloadSaved;_timer.Stop();if(_editing&&!_busy){DiscardDraft();SetOverviewStatus("Editor closed because the propulsion page was removed. Draft not applied.");}};
        EditorOverlay.KeyDown+=(_,e)=>{if(e.Key==Key.Escape&&_editing&&!_busy){DiscardDraft();RefreshFromModel();e.Handled=true;}};
        DataContextChanged+=(_,_)=>{if(!_busy)RefreshFromModel();};
        SizeChanged+=(_,_)=>{
            var narrow=Bounds.Width<760;Workspace.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(340);
            Grid.SetColumn(Inspector,narrow?0:1);Grid.SetRow(Inspector,narrow?1:0);
            // Same responsive breakpoints and configuration/preview placement as VSP.
            var stackedOverview=Bounds.Width<720;
            Grid.SetColumnSpan(ConfigurationStack,stackedOverview?2:1);
            Grid.SetColumn(VesselPreviewCard,stackedOverview?0:1);
            Grid.SetRow(VesselPreviewCard,stackedOverview?1:0);
            Grid.SetColumnSpan(VesselPreviewCard,stackedOverview?2:1);
            VesselPreviewCard.Margin=stackedOverview?new Thickness(0,12,0,0):new Thickness(12,0,0,0);
            var stackedCards=Bounds.Width<920;
            for(var i=0;i<4;i++)
            {
                Grid.SetColumn(_cards[i],stackedCards?0:i%2);
                Grid.SetRow(_cards[i],stackedCards?i:i/2);
                Grid.SetColumnSpan(_cards[i],stackedCards?2:1);
            }
            DriveCards.RowSpacing=0;
            for(var i=0;i<4;i++)_cards[i].Margin=new Thickness(0,(stackedCards?i:i/2)>0?12:0,0,0);
            GeometryCanvas.Height=narrow?330:440;
        };
        RefreshInspector();
    }
    // The overview lives inside a vertical ScrollViewer. Resize its explicit
    // canvas height so the auto-sized drive cards naturally move below it.
    private void AddGeometryCell(Control control,int row,int column)
    {Grid.SetRow(control,row);Grid.SetColumn(control,column);GeometryTable.Children.Add(control);}
    private void ReloadSaved()
    {
        if(_editing||_busy)return;
        var saved=_settings.LoadOmniPresentation();
        _presentation=(saved.Kind==1?1:0,(decimal)Math.Clamp(saved.Length,.1,10000),(decimal)Math.Clamp(saved.Beam,.1,10000),saved.Axes,saved.Arms);
        _offline=_settings.LoadOmniOfflineDraft();SetPreviewHeight(saved.PreviewHeight);
    }
    private void SavePresentation()
    {
        _settings.SaveOmniPresentation(new ApplicationSettingsStore.OmniPresentationSettings{Kind=_presentation.Kind,Length=(double)_presentation.Length,Beam=(double)_presentation.Beam,Axes=_presentation.Axes,Arms=_presentation.Arms,PreviewHeight=LiveCanvas.Height});
    }
    private void SetPreviewHeight(double height)
    {
        LiveCanvas.Height=Math.Clamp(height,LiveCanvas.MinHeight,LiveCanvas.MaxHeight);
        LiveCanvas.InvalidateVisual();
    }
    private void PreviewResize_PointerPressed(object? sender,PointerPressedEventArgs e)
    {
        if(_editing||_previewResizePointer is not null)return;
        if(!e.GetCurrentPoint(PreviewResizeHandle).Properties.IsLeftButtonPressed && e.Pointer.Type!=PointerType.Touch)return;
        if(e.ClickCount==2){SetPreviewHeight(208);SavePresentation();e.Handled=true;return;}
        _previewResizePointer=e.Pointer;
        _previewResizeStartY=e.GetPosition(this).Y;
        _previewResizeStartHeight=LiveCanvas.Height;
        PreviewResizeHandle.Focus();
        e.Pointer.Capture(PreviewResizeHandle);
        e.Handled=true;
    }
    private void PreviewResize_PointerMoved(object? sender,PointerEventArgs e)
    {
        if(e.Pointer!=_previewResizePointer)return;
        SetPreviewHeight(_previewResizeStartHeight+e.GetPosition(this).Y-_previewResizeStartY);
        e.Handled=true;
    }
    private void PreviewResize_PointerReleased(object? sender,PointerReleasedEventArgs e)
    {
        if(e.Pointer!=_previewResizePointer)return;
        _previewResizePointer=null;
        e.Pointer.Capture(null);
        SavePresentation();
        e.Handled=true;
    }
    private void PreviewResize_PointerCaptureLost(object? sender,PointerCaptureLostEventArgs e)
    {
        if(e.Pointer==_previewResizePointer){_previewResizePointer=null;SavePresentation();}
    }
    private void PreviewResize_KeyDown(object? sender,KeyEventArgs e)
    {
        if(_editing)return;
        if(e.Key==Key.Down)SetPreviewHeight(LiveCanvas.Height+20);
        else if(e.Key==Key.Up)SetPreviewHeight(LiveCanvas.Height-20);
        else if(e.Key==Key.Home)SetPreviewHeight(LiveCanvas.MinHeight);
        else return;
        SavePresentation();
        e.Handled=true;
    }
    private void AddField(StackPanel target,Dictionary<string,NumericUpDown> dictionary,string key,string title,decimal min,decimal max,decimal step,string format)
    {
        var row=new Grid{ColumnDefinitions=new ColumnDefinitions("*,120"),ColumnSpacing=6};
        var labels=new StackPanel{Spacing=2};labels.Children.Add(new TextBlock{Text=UiLanguage.Text(title),TextWrapping=Avalonia.Media.TextWrapping.Wrap});
        var name=new TextBlock{FontSize=10};labels.Children.Add(name);_labels[key]=name;row.Children.Add(labels);
        var input=new NumericUpDown{Minimum=min,Maximum=max,Increment=step,FormatString=format};Grid.SetColumn(input,1);row.Children.Add(input);dictionary[key]=input;
        input.ValueChanged+=(_,_)=>{if(_refreshing||!_editing||_busy||input.Value is not decimal value)return;_draft[ReferenceEquals(dictionary,_fields)?OmniGeometry.Key(Index,key):key]=(double)value/(key is "MAX" or "SLEW"?100:1);RefreshCanvas();};
        target.Children.Add(row);
    }
    private void RefreshFromModel()
    {
        if(_busy||DataContext is not MainWindowViewModel model)return;

        if(_editing&&(!IsEffectivelyVisible||!model.IsOmniWorkspace)){DiscardDraft();SetOverviewStatus("Draft discarded because the active propulsion changed.");}
        var session=model.VesselLayoutSession;
        if(_model!=model||_session!=session)
        { var wasEditing=_editing;DiscardDraft();_model=model;_session=session;_baseline=null;_offline=_settings.LoadOmniOfflineDraft();_draft=session.Offline?new(_offline):OmniGeometry.Barge();SetOverviewStatus(wasEditing?"Vehicle session changed; draft discarded. Reload before editing.":"");RefreshInspector(); }
        var live=session.Offline?null:model.ReadOmniDraft();
        if(!_editing&&live is not null&&(_baseline is null||live.Any(p=>!_baseline.TryGetValue(p.Key,out var v)||v!=p.Value)))
        {_baseline=live;_draft=new(live);RefreshInspector();}
        var available=live is not null&&model.IsVehicleReady;
        if(_editing && _baseline is not null && live is not null && _baseline.Any(p=>live[p.Key]!=p.Value))
        { DiscardDraft();_baseline=live;_draft=new(live);RefreshInspector();SetOverviewStatus("Confirmed parameters changed; draft discarded. Open the editor again."); }
        ConnectionStatus.Text=session.Offline?UiLanguage.Text("Offline configuration · saved locally"):available?UiLanguage.Text("Confirmed device parameters · geometry changes require all drives disabled"):UiLanguage.Text("Waiting for complete OMNI+ parameter snapshot");
        EditorOverlay.IsVisible=_editing;
        Overview.IsEnabled=!_editing;
        EditButton.IsEnabled=!_editing&&model.IsOmniWorkspace&&(session.Offline||available&&model.CanEditVehicleConfiguration);
        UpdateApplyState();
        CancelButton.IsEnabled=_editing;DisableButton.IsEnabled=available&&model.CanApplyOmni&&!_editing;
        NominalButton.IsEnabled=_editing;DriveEnable.IsEnabled=_editing;GeometryCanvas.Editing=_editing;
        foreach(var f in _fields.Values.Concat(_shared.Values))f.IsEnabled=_editing;
        var current=live??(session.Offline?_offline:OmniGeometry.Barge());
        for(var i=0;i<4;i++)
        {
            var outputs=model.Routing.ConfirmedOmniOutputs(i);
            var cardPulse=model.ReadOmniTelemetry(OmniGeometry.TelemetryNames[i]);
            _cardOutput[i].Text=cardPulse is double cardPwm&&cardPwm>=1000&&cardPwm<=2000?$"{cardPwm:F0} µs":"— µs";
            _cardGeometry[i].Text=$"X {current[OmniGeometry.Key(i,"X")]:F2} m · Y {current[OmniGeometry.Key(i,"Y")]:F2} m\nF {current[OmniGeometry.Key(i,"F")]:F2} · {(current[OmniGeometry.Key(i,"SIGN")]>0?"+":"−")} polarity";
            var route=outputs.Length==1?outputs[0]:null;
            var outputText=route is not null && model.Routing.TryGetEndpointLiveTelemetry(route,out var actual,out _,out _) ? $"{route}: {actual} µs" : outputs.Length==0?"—":string.Join(", ",outputs)+" · output telemetry unavailable";
            _cardState[i].Text=$"{(live is null?(session.Offline?"Offline draft":"Enable unknown"):live[OmniGeometry.Key(i,"ENABLE")]==1?"Enabled":"Disabled")} · {outputText}";
        }
        var routes=model.Routing.ConfirmedOmniOutputs(Index);
        var pwm=model.ReadOmniTelemetry(OmniGeometry.TelemetryNames[Index]);
        var armed=model.ReadOmniTelemetry("OMNI_ARM");
        NavState.Text=$"{(live is null?"Drive state unknown":$"{OmniGeometry.Enables.Count(n=>live[n]==1)}/4 drives enabled{(OmniGeometry.Enables.Any(n=>live[n]!=1)?" · group inhibited":"")}")} · {model.Routing.OmniRouteReadiness(true)}\nNavigation: {model.Navigation.RequestedMode} · {model.Navigation.ReportedState} · {(armed is null?"Arming telemetry unavailable":armed==1?"Armed":"Disarmed — check Free mode and centred controls")} · {model.Navigation.Reasons}"+(model.Routing.HasModifiedRoutes?" · Router changes pending (confirmed assignments shown)":"");
        DriveState.Text=$"Routed output: {(routes.Length==0?"—":string.Join(", ",routes))} · {(live is null?"enable unknown":live[OmniGeometry.Key(Index,"ENABLE")]==1?"enabled":"disabled")}\nComponent command: {(pwm is double pulse?$"{pulse:F0} µs":"— (no fresh telemetry)")}";
        LiveCanvas.Commands=Enumerable.Range(0,4).Select(i=>OmniGeometry.Command(live,i,model.ReadOmniTelemetry(OmniGeometry.TelemetryNames[i]))).ToArray();
        for(var i=0;i<4;i++)
        {
            var u=LiveCanvas.Commands[i];_commandBars[i].Value=u;_commandBars[i].InvalidateVisual();
            _commandText[i].Text=u is null?UiLanguage.Text("Command unavailable"):Math.Abs(u.Value)<.01?UiLanguage.Text("Neutral"):$"{Math.Abs(u.Value):P0} · {(i<2?(u>0?UiLanguage.Text("Forward"):UiLanguage.Text("Reverse")):(u>0?UiLanguage.Text("Starboard"):UiLanguage.Text("Port")))}";
        }
        LiveCanvas.Draft=current;
        LiveCanvas.Boat=_presentation.Kind==1;LiveCanvas.HullLength=(double)_presentation.Length;LiveCanvas.HullBeam=(double)_presentation.Beam;
        LiveCanvas.ShowAxes=_presentation.Axes;LiveCanvas.ShowArms=false;LiveCanvas.Editing=false;LiveCanvas.InvalidateVisual();
        Capacity.Text=CapacityText(current)+(live is null&&!session.Offline?" · Example geometry only":"");
        RefreshCanvas();
    }
    private void RefreshInspector()
    {
        _refreshing=true;try{
            DriveEnable.IsChecked=_draft[OmniGeometry.Key(Index,"ENABLE")]==1;
            ReverseDirection.IsChecked=_draft[OmniGeometry.Key(Index,"SIGN")]==-1;
            ParameterHint.SetParameter(DriveEnable,OmniGeometry.Key(Index,"ENABLE"));ParameterHint.SetParameter(ReverseDirection,OmniGeometry.Key(Index,"SIGN"));
            foreach(var (f,input) in _fields){var name=OmniGeometry.Key(Index,f);_labels[f].Text=name;ParameterHint.SetParameter(input,name);SetNumber(input,_draft[name]*(f is "MAX" or "SLEW"?100:1));}
            for(var i=0;i<4;i++)for(var j=0;j<3;j++){var n=OmniGeometry.Key(i,new[]{"X","Y","F"}[j]);ParameterHint.SetParameter(_geometryFields[i,j],n);SetNumber(_geometryFields[i,j],_draft[n]*(j<2?100:1));}
            foreach(var (n,input) in _shared){_labels[n].Text=n;ParameterHint.SetParameter(input,n);SetNumber(input,_draft[n]);}
        }finally{_refreshing=false;}
        RefreshCanvas();
    }
    private static void SetNumber(NumericUpDown n,double value)
    {if(double.IsFinite(value)&&value>=(double)decimal.MinValue&&value<=(double)decimal.MaxValue){var v=(decimal)value;if(v<n.Minimum)n.Minimum=v;if(v>n.Maximum)n.Maximum=v;n.Value=v;}}
    private void RefreshCanvas()
    {
        GeometryCanvas.Draft=_draft;GeometryCanvas.Selected=Index;GeometryCanvas.Editing=_editing&&!_busy;
        GeometryCanvas.Boat=HullChoice.SelectedIndex==1;GeometryCanvas.HullLength=(double)(HullLength.Value??1.6m);GeometryCanvas.HullBeam=(double)(HullBeam.Value??1m);
        GeometryCanvas.ShowAxes=Axes.IsChecked==true;GeometryCanvas.ShowArms=Arms.IsChecked==true;GeometryCanvas.InvalidateVisual();
        DraftCapacity.Text=CapacityText(_draft);
        for(var i=0;i<4;i++)
        {
            if(i==Index){if(!_driveButtons[i].Classes.Contains("primary"))_driveButtons[i].Classes.Add("primary");}
            else _driveButtons[i].Classes.Remove("primary");
        }
        UpdateApplyState();
        var arm=Index<2?-_draft[OmniGeometry.Key(Index,"Y")]:_draft[OmniGeometry.Key(Index,"X")];
        DriveDetail.Text=$"Fixed axis: {(Index<2?"0° forward":"90° starboard")} · signed yaw lever {arm:F2} m";
    }
    private bool PresentationChanged()=>_presentation!=(HullChoice.SelectedIndex,HullLength.Value??1.6m,HullBeam.Value??1m,Axes.IsChecked==true,Arms.IsChecked==true);
    private void UpdateApplyState()
    {
        var baseline=_session?.Offline==true?_offline:_baseline;
        var changes=baseline is null?Array.Empty<string>():OmniGeometry.DraftNames.Where(n=>baseline[n]!=_draft[n]).ToArray();
        var reason=!_editing||_busy?"":!OmniGeometry.Valid(_draft)?"Invalid geometry or calibration":baseline is null?"Waiting for confirmed parameters":changes.Length==0&&!PresentationChanged()?"No changes":_session?.Offline==true?"Save locally only — no controller writes":changes.Length==0&&PresentationChanged()?"":_model?.CanApplyOmni!=true?"Vehicle unavailable, locked, busy or reboot required":changes.Any(n=>!OmniGeometry.Enables.Contains(n))&&OmniGeometry.Enables.Any(n=>baseline[n]!=0)?"Disable all four drives before changing geometry or calibration":changes.Any(n=>!OmniGeometry.Enables.Contains(n))&&changes.Any(n=>OmniGeometry.Enables.Contains(n)&&_draft[n]!=0)?"Enable drives in a separate draft after calibration": "";
        ApplyButton.IsEnabled=_editing&&!_busy&&(reason.Length==0||_session?.Offline==true&&reason.StartsWith("Save locally",StringComparison.Ordinal));
        DraftStatus.Text=string.Format(UiLanguage.ResourceText("OmniDraftCount"),changes.Length)+(reason.Length==0?"":" · "+UiLanguage.Text(reason));
        ApplyButton.Content=UiLanguage.ResourceText(_session?.Offline==true?"OmniSaveLocal":"OmniApply");
    }
    private static string CapacityText(IReadOnlyDictionary<string,double> draft)
    {
        var a=OmniGeometry.Capacity(draft);
        return $"{(OmniGeometry.Valid(draft)?"Valid geometry · nominal scales":"Invalid geometry or settings")} · Surge {a.Surge:F2} · Sway {a.Sway:F2} · Yaw {a.Yaw:F2} (consistent force units)";
    }
    private void SetOverviewStatus(string text){OverviewStatus.Text=text;OverviewStatus.IsVisible=!string.IsNullOrEmpty(text);}
    private void LoadPresentation()
    {
        HullChoice.SelectedIndex=_presentation.Kind;HullLength.Value=_presentation.Length;HullBeam.Value=_presentation.Beam;
        Axes.IsChecked=_presentation.Axes;Arms.IsChecked=_presentation.Arms;
    }
    private void CloseOverlay()
    {
        if(_overlayHost is not null && _overlayParent is not null)
        { _overlayHost.Children.Remove(EditorOverlay);_overlayHost.IsVisible=false;_overlayParent.Children.Add(EditorOverlay);_overlayHost=null;_overlayParent=null; }
    }
    private void DiscardDraft()
    {
        _editing=false;EditorOverlay.IsVisible=false;Overview.IsEnabled=true;CloseOverlay();
        _draft=_session?.Offline==true?new(_offline):_baseline is null?OmniGeometry.Barge():new(_baseline);
        LoadPresentation();RefreshInspector();
    }
    private void Router_Click(object? sender,RoutedEventArgs e)
    {if(this.FindAncestorOfType<MainView>() is {} shell)shell.OpenOmniRouter();}
    private void Edit_Click(object? sender,RoutedEventArgs e)
    {
        RefreshFromModel();if(!EditButton.IsEnabled)return;
        _draft=_session?.Offline==true?new(_offline):_baseline is null?OmniGeometry.Barge():new(_baseline);LoadPresentation();_editing=true;
        if(this.FindAncestorOfType<MainView>() is {} shell && shell.FindControl<Grid>("OmniOverlayHost") is {} host && EditorOverlay.Parent is Grid parent)
        { _overlayParent=parent;_overlayHost=host;parent.Children.Remove(EditorOverlay);host.Children.Add(EditorOverlay);host.IsVisible=true; }
        Status.Text="Draft only. Drag or edit coordinates; nothing is sent until Apply. Disconnect drives before calibration.";
        RefreshInspector();RefreshFromModel();CancelButton.Focus();
    }
    private void Cancel_Click(object? sender,RoutedEventArgs e)
    {if(_busy)return;DiscardDraft();SetOverviewStatus("");RefreshFromModel();EditButton.Focus();}
    private void Reset_Click(object? sender,RoutedEventArgs e){if(_busy)return;_draft=_session?.Offline==true?new(_offline):_baseline is null?OmniGeometry.Barge():new(_baseline);LoadPresentation();RefreshInspector();}
    private async void Export_Click(object? sender,RoutedEventArgs e)
    {
        if(_busy||!OmniGeometry.Valid(_draft)||TopLevel.GetTopLevel(EditorOverlay) is not {} top)return;
        try
        {
            var file=await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{Title="Export OMNI+ configuration",SuggestedFileName="omni-plus.param",DefaultExtension="param"});
            if(file is null)return;
            await using var stream=await file.OpenWriteAsync();using var writer=new StreamWriter(stream);
            await writer.WriteLineAsync("# Geometry/calibration draft. Drive enables forced off; routes and family selection are not included.");
            foreach(var n in OmniGeometry.DraftNames)await writer.WriteLineAsync(n+" "+(OmniGeometry.Enables.Contains(n)?0:_draft[n]).ToString("G9",System.Globalization.CultureInfo.InvariantCulture));
            Status.Text="Configuration exported with drive enables off. Review before importing.";
        }
        catch(Exception ex){Status.Text=ex.Message;}
    }
    private void Nominal_Click(object? sender,RoutedEventArgs e){if(!_editing)return;var c=OmniGeometry.Capacity(_draft);double[] v=[c.Surge,c.Sway,c.Yaw];for(var i=0;i<3;i++)_draft[OmniGeometry.Limits[i]]=v[i];RefreshInspector();}
    private async void Apply_Click(object? sender,RoutedEventArgs e)
    {
        if(_busy||_session is not {} session||_model is null||!ApplyButton.IsEnabled)return;
        if(session.Offline)
        {
            _offline=new(_draft);_settings.SaveOmniOfflineDraft(_offline);
            _presentation=(HullChoice.SelectedIndex,HullLength.Value??1.6m,HullBeam.Value??1m,Axes.IsChecked==true,Arms.IsChecked==true);SavePresentation();DiscardDraft();SetOverviewStatus("Saved locally. No parameters sent to controller.");RefreshFromModel();return;
        }
        if(_baseline is null)return;
        if(OmniGeometry.DraftNames.All(n=>_baseline[n]==_draft[n]))
        {
            _presentation=(HullChoice.SelectedIndex,HullLength.Value??1.6m,HullBeam.Value??1m,Axes.IsChecked==true,Arms.IsChecked==true);SavePresentation();DiscardDraft();SetOverviewStatus("Presentation saved locally; no parameter writes.");RefreshFromModel();return;
        }
        _busy=true;IsEnabled=false;EditorOverlay.IsEnabled=false;Status.Text="Writing and verifying changed parameters…";try{await _model.ApplyOmniDraftAsync(_baseline,new Dictionary<string,double>(_draft),session);SetOverviewStatus("Draft applied and read back.");_presentation=(HullChoice.SelectedIndex,HullLength.Value??1.6m,HullBeam.Value??1m,Axes.IsChecked==true,Arms.IsChecked==true);SavePresentation();_editing=false;_baseline=null;CloseOverlay();}
        catch(InvalidOperationException ex){Status.Text=ex.Message;} // preflight refusal: retain the draft
        catch(Exception ex){SetOverviewStatus(ex.Message);_editing=false;_baseline=null;CloseOverlay();LoadPresentation();} // uncertain/partial write: reload confirmed values
        finally{_busy=false;IsEnabled=true;EditorOverlay.IsEnabled=true;RefreshFromModel();RefreshInspector();}
    }
    private async void Disable_Click(object? sender,RoutedEventArgs e)
    {
        if(_busy||_session is not {} session||_model is null)return;_busy=true;IsEnabled=false;
        try{await _model.DisableOmniDrivesAsync(session);SetOverviewStatus("All four enable parameters confirmed off. Verify physical stop before editing.");}
        catch(Exception ex){SetOverviewStatus(ex.Message);}finally{_busy=false;_baseline=null;IsEnabled=true;RefreshFromModel();}
    }
}
