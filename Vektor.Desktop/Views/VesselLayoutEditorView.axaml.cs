using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Views;

/// <summary>Settings-only draft editor. Does not touch propulsion firmware parameters.</summary>
public sealed partial class VesselLayoutEditorView : UserControl
{
    private readonly ApplicationSettingsStore _store = new();
    private readonly Dictionary<int, VesselLayoutProfile> _drafts = new();
    private readonly HashSet<string> _newAssets = new(StringComparer.Ordinal);
    private VesselPreviewViewModel? _editorModel;
    private VesselLayoutProfile _draft = VesselLayoutProfile.Default(1);
    private int _configuration = 1;
    private string _selectedPart = "vsp1";
    private string _selectedHandle = "vsp1";
    private bool _syncing;

    public event Action? EditorClosed;

    public VesselLayoutEditorView()
    {
        AvaloniaXamlLoader.Load(this);
        var preview = this.FindControl<VesselPreviewControl>("EditingPreview")!;
        preview.LayoutSelected += OnSelected;
        preview.LayoutEdited += OnDragged;
        SizeChanged += (_, _) => AdaptLayout();
    }

    public void Begin(SettingsViewModel settings, VspUnitPresentationViewModel? vsp1,
        VspUnitPresentationViewModel? vsp2, int configuration)
    {
        if (OperatingSystem.IsBrowser()) return;
        _drafts.Clear();
        _newAssets.Clear();
        for (var id = 1; id <= 3; id++) _drafts[id] = _store.LoadVesselLayout(id).Clone();
        _editorModel = new VesselPreviewViewModel(settings,
            vsp1 ?? new VspUnitPresentationViewModel("VSP1"),
            vsp2 ?? new VspUnitPresentationViewModel("VSP2"));
        this.FindControl<VesselPreviewControl>("EditingPreview")!.VesselModel = _editorModel;
        _configuration = configuration is >= 1 and <= 3 ? configuration : 1;
        this.FindControl<ComboBox>("VesselPicker")!.SelectedIndex = _configuration - 1;
        LoadDraft();
        IsVisible = true;
        AdaptLayout();
    }

    private void AdaptLayout()
    {
        var grid = this.FindControl<Grid>("EditorBody")!;
        var narrow = Bounds.Width < 730;
        grid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        grid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(310);
        grid.RowDefinitions.Clear();
        grid.RowDefinitions.Add(new RowDefinition(narrow ? GridLength.Auto : new GridLength(1, GridUnitType.Star)));
        if (narrow) grid.RowDefinitions.Add(new RowDefinition(new GridLength(1, GridUnitType.Star)));
        var inspector = this.FindControl<ScrollViewer>("EditorInspectorScroll")!;
        Grid.SetRow(inspector, narrow ? 1 : 0);
        Grid.SetColumn(inspector, narrow ? 0 : 1);
        this.FindControl<Grid>("EditorCanvasPanel")!.MinHeight = narrow ? 185 : 220;
    }

    private void LoadDraft()
    {
        _draft = _drafts[_configuration];
        if (_editorModel is not null) _editorModel.VesselConfiguration = _configuration;
        var preview = this.FindControl<VesselPreviewControl>("EditingPreview")!;
        preview.EditingLayout = _draft;
        _selectedPart = "vsp1";
        _selectedHandle = "vsp1";
        UpdateFields();
        preview.RefreshEditingLayout();
        this.FindControl<TextBlock>("EditorStatus")!.Text = UiLanguage.ResourceText("VesselLayoutSavedOnlyOnApply");
    }

    private void VesselChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_drafts.Count != 3 || sender is not ComboBox picker || picker.SelectedIndex < 0) return;
        _configuration = picker.SelectedIndex + 1;
        LoadDraft();
    }

    private VesselLayoutComponent SelectedComponent() => _selectedPart switch
    {
        "vsp2" => _draft.Vsp2, "bow" => _draft.Bow, "stern" => _draft.Stern, _ => _draft.Vsp1
    };

    private void SelectPart_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id }) SetSelectedPart(id);
    }

    private void SetSelectedPart(string id)
    {
        var changedTarget = !string.Equals(_selectedHandle, id, StringComparison.Ordinal);
        _selectedHandle = id;
        _selectedPart = id switch
        {
            "vsp1-label" => "vsp1", "vsp2-label" => "vsp2",
            "bow-label" => "bow", "stern-label" => "stern", _ => id
        };
        UpdateFields();
        if (changedTarget)
            this.FindControl<ScrollViewer>("EditorInspectorScroll")!.Offset = new Vector(0, 0);
    }

    private void EditTarget_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        SetSelectedPart(_selectedPart + (target == "label" ? "-label" : string.Empty));
    }

    private void OnSelected(string id) => SetSelectedPart(id);

    private void OnDragged(string id)
    {
        SetSelectedPart(id);
        this.FindControl<TextBlock>("EditorStatus")!.Text = UiLanguage.ResourceText("VesselLayoutUnsaved");
    }

    private void UpdateFields()
    {
        _syncing = true;
        try
        {
            var owner = _selectedPart switch
            {
                "vsp1" => "VSP 1", "vsp2" => "VSP 2",
                "bow" => UiLanguage.ResourceText("VesselLayoutBow"),
                _ => UiLanguage.ResourceText("VesselLayoutStern")
            };
            var labelSelected = _selectedHandle.EndsWith("-label", StringComparison.Ordinal);
            this.FindControl<TextBlock>("SelectedPartLabel")!.Text = owner + " · " +
                UiLanguage.ResourceText(labelSelected ? "VesselLayoutEditLabel" : "VesselLayoutEditSymbol");
            this.FindControl<TextBlock>("LinkedPartHint")!.Text =
                UiLanguage.ResourceText("VesselLayoutLinkedTo") + " " + owner + " · " +
                UiLanguage.ResourceText(labelSelected ? "VesselLayoutEditSymbol" : "VesselLayoutEditLabel");
            var part = SelectedComponent();
            var preview = this.FindControl<VesselPreviewControl>("EditingPreview")!;
            preview.SelectedLayoutPart = _selectedHandle;
            foreach (var (controlName, id) in new[]
            {
                ("SelectVsp1", "vsp1"), ("SelectVsp2", "vsp2"),
                ("SelectBow", "bow"), ("SelectStern", "stern")
            })
                this.FindControl<Button>(controlName)!.Classes.Set("selected", id == _selectedPart);
            this.FindControl<Button>("EditSymbolButton")!.Classes.Set("selected", !labelSelected);
            this.FindControl<Button>("EditLabelButton")!.Classes.Set("selected", labelSelected);
            this.FindControl<StackPanel>("LabelEditorSection")!.IsVisible = labelSelected;
            this.FindControl<StackPanel>("SymbolEditorSection")!.IsVisible = !labelSelected;
            var enabled = this.FindControl<CheckBox>("SelectedPartEnabled")!;
            enabled.IsVisible = _selectedPart is "bow" or "stern";
            enabled.IsChecked = part.Enabled;
            this.FindControl<TextBlock>("SelectedPartHint")!.Text = labelSelected
                ? UiLanguage.ResourceText("VesselLayoutLabelSelectionHint")
                : UiLanguage.ResourceText("VesselLayoutSymbolSelectionHint");
            var maxLabelX = _selectedPart is "bow" or "stern" ? 504m / 620 * 100 : 542m / 620 * 100;
            this.FindControl<NumericUpDown>("LabelPositionX")!.Maximum = maxLabelX;
            this.FindControl<NumericUpDown>("LabelPositionX")!.Value = (decimal)(part.LabelX * 100);
            this.FindControl<NumericUpDown>("LabelPositionY")!.Value = (decimal)(part.LabelY * 100);
            this.FindControl<NumericUpDown>("PartOpacity")!.Value = (decimal)(part.Opacity * 100);
            this.FindControl<NumericUpDown>("PositionX")!.Value = (decimal)(part.X * 100);
            this.FindControl<NumericUpDown>("PositionY")!.Value = (decimal)(part.Y * 100);
            this.FindControl<NumericUpDown>("PartScale")!.Value = (decimal)(part.Scale * 100);
            this.FindControl<NumericUpDown>("PartRotation")!.Value = (decimal)part.Rotation;
            this.FindControl<NumericUpDown>("ImageScale")!.Value = (decimal)(_draft.ImageScale * 100);
            this.FindControl<NumericUpDown>("ImageOpacity")!.Value = (decimal)(_draft.ImageOpacity * 100);
            this.FindControl<NumericUpDown>("ImageOffsetX")!.Value = (decimal)(_draft.ImageOffsetX * 100);
            this.FindControl<NumericUpDown>("ImageOffsetY")!.Value = (decimal)(_draft.ImageOffsetY * 100);
            this.FindControl<TextBlock>("CurrentImageLabel")!.Text = _draft.ImageAsset is null
                ? UiLanguage.ResourceText("VesselLayoutBuiltin") : UiLanguage.ResourceText("VesselLayoutCustom");
        }
        finally { _syncing = false; }
    }

    private static double Percent(NumericUpDown? control, double fallback) =>
        control?.Value is { } value ? (double)value / 100 : fallback;

    private void PartValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_syncing || _drafts.Count != 3) return;
        var part = SelectedComponent();
        part.X = Math.Clamp(Percent(this.FindControl<NumericUpDown>("PositionX"), part.X), 0, 1);
        part.Y = Math.Clamp(Percent(this.FindControl<NumericUpDown>("PositionY"), part.Y), 0, 1);
        part.Scale = Math.Clamp(Percent(this.FindControl<NumericUpDown>("PartScale"), part.Scale), .4, 2);
        part.Rotation = (double)(this.FindControl<NumericUpDown>("PartRotation")?.Value ?? (decimal)part.Rotation);
        part.Opacity = Math.Clamp(Percent(this.FindControl<NumericUpDown>("PartOpacity"), part.Opacity), .1, 1);
        Refresh();
    }

    private void LabelValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_syncing || _drafts.Count != 3 || _selectedPart is not ("vsp1" or "vsp2")) return;
        var part = SelectedComponent();
        var maxX = (_selectedPart is "bow" or "stern" ? 504.0 : 542.0) / 620;
        part.LabelX = Math.Clamp(Percent(this.FindControl<NumericUpDown>("LabelPositionX"), part.LabelX), 0, maxX);
        part.LabelY = Math.Clamp(Percent(this.FindControl<NumericUpDown>("LabelPositionY"), part.LabelY), 0, 198.0 / 220);
        Refresh();
    }

    private void ImageValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_syncing || _drafts.Count != 3) return;
        _draft.ImageScale = Math.Clamp(Percent(this.FindControl<NumericUpDown>("ImageScale"), 1), .5, 2.5);
        _draft.ImageOpacity = Math.Clamp(Percent(this.FindControl<NumericUpDown>("ImageOpacity"), 1), .1, 1);
        _draft.ImageOffsetX = Math.Clamp(Percent(this.FindControl<NumericUpDown>("ImageOffsetX"), 0), -.5, .5);
        _draft.ImageOffsetY = Math.Clamp(Percent(this.FindControl<NumericUpDown>("ImageOffsetY"), 0), -.5, .5);
        Refresh();
    }

    private void SelectedThrusterChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncing || _drafts.Count != 3 || _selectedPart is "vsp1" or "vsp2") return;
        SelectedComponent().Enabled = this.FindControl<CheckBox>("SelectedPartEnabled")!.IsChecked == true;
        Refresh();
    }

    private void Refresh()
    {
        _draft.Customized = true;
        this.FindControl<VesselPreviewControl>("EditingPreview")!.RefreshEditingLayout();
        this.FindControl<TextBlock>("EditorStatus")!.Text = UiLanguage.ResourceText("VesselLayoutUnsaved");
    }

    private async void Upload_Click(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } topLevel || OperatingSystem.IsBrowser()) return;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiLanguage.ResourceText("VesselLayoutUpload"), AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("PNG / JPEG") { Patterns = ["*.png", "*.jpg", "*.jpeg"] }]
            });
            var file = files.FirstOrDefault();
            if (file is null) return;
            await using var input = await file.OpenReadAsync();
            var asset = await VesselLayoutImageStore.ImportAsync(input, file.Name);
            _newAssets.Add(asset);
            _draft.ImageAsset = asset;
            Refresh();
            UpdateFields();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            this.FindControl<TextBlock>("EditorStatus")!.Text = error.Message;
        }
    }

    private void DefaultImage_Click(object? sender, RoutedEventArgs e)
    {
        _draft.ImageAsset = null;
        _draft.ImageScale = 1;
        _draft.ImageOffsetX = 0;
        _draft.ImageOffsetY = 0;
        Refresh();
        UpdateFields();
    }

    private void Restore_Click(object? sender, RoutedEventArgs e)
    {
        _drafts[_configuration] = VesselLayoutProfile.Default(_configuration);
        LoadDraft();
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        _store.SaveVesselLayouts(_drafts);
        Finish();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Finish(cancel: true);

    private void Finish(bool cancel = false)
    {
        var used = cancel ? new HashSet<string>(StringComparer.Ordinal) :
            _drafts.Values.Select(profile => profile.ImageAsset).Where(name => name is not null)
                .Select(name => name!).ToHashSet(StringComparer.Ordinal);
        foreach (var asset in _newAssets)
            if (!used.Contains(asset)) VesselLayoutImageStore.Delete(asset);
        _newAssets.Clear();
        this.FindControl<VesselPreviewControl>("EditingPreview")!.EditingLayout = null;
        this.FindControl<VesselPreviewControl>("EditingPreview")!.VesselModel = null;
        _editorModel?.DetachFromSettings();
        _editorModel = null;
        IsVisible = false;
        EditorClosed?.Invoke();
    }
}
