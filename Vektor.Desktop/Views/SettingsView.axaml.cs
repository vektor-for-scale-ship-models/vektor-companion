using System.ComponentModel;
using Avalonia;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using System.Text;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Services;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Views;

public sealed partial class SettingsView : UserControl
{
    private const string HistoryGridLayoutKey = "Settings.ChangesHistory";
    private readonly ApplicationSettingsStore _settingsStore = new();
    private SettingsViewModel? _settingsModel;
    private bool _updatingOutlineSelection;

    private sealed record TopicNavigation(SettingsTopic Topic, TabItem Tab, ScrollViewer Scroll,
        Border Rail, ComboBox Jump, Dictionary<string, Button> Buttons);
    private readonly List<TopicNavigation> _topics = [];
    private bool _topicRefreshQueued;
    private Grid[] _preferenceRows = [];

    public SettingsView()
    {
        AvaloniaXamlLoader.Load(this);
        // Initial selection is raised inside XAML loading, before this view's name
        // scope is available. Subscribe only after all named controls are registered.
        this.FindControl<TabControl>("SettingsTabs")!.SelectionChanged += SettingsTabs_SelectionChanged;
        InitializeTopics();
        if (OperatingSystem.IsBrowser())
            this.FindControl<Button>("VesselLayoutOpenButton")!.IsVisible = false;
        UiLayoutPersistence.RestoreColumns(this.FindControl<DataGrid>("ChangesHistoryGrid")!, HistoryGridLayoutKey, _settingsStore);
        AttachedToVisualTree += (_, _) =>
        {
            AttachShellDataContexts();
            ApplyResponsiveLayout();
            ResetInterfaceScroll();
            Dispatcher.UIThread.Post(UpdateSettingsOutlines, DispatcherPriority.Loaded);
        };
        DataContextChanged += (_, _) => AttachSettingsModel();
        AttachSettingsModel();
        SizeChanged += (_, _) => ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        var narrow = Bounds.Width < 550;
        var textScale = Math.Clamp((_settingsModel?.UiTextScalePercent ?? 100) / 100.0, 0.9, 1.25);
        foreach (var grid in _preferenceRows)
        {
            grid.ColumnDefinitions[0].Width = new GridLength((narrow ? 110 : 170) * textScale);
            grid.ColumnDefinitions[1].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(220 * textScale);
            grid.ColumnDefinitions[2].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        }

        foreach (var name in new[] { "AboutApplicationGrid", "AboutPlatformGrid", "AboutMavlinkGrid" })
        {
            var grid = this.FindControl<Grid>(name)!;
            grid.ColumnDefinitions[0].Width = new GridLength(narrow ? 125 : 190);
            grid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
        }

        var touchNarrow = UiPlatform.IsNarrowTouch(Bounds.Width);
        var root = this.FindControl<Grid>("SettingsRoot")!;
        var header = this.FindControl<Grid>("SettingsHeaderGrid")!;
        var title = this.FindControl<TextBlock>("SettingsHeaderTitle")!;
        var status = this.FindControl<TextBlock>("SettingsHeaderStatus")!;
        var mobileCategory = this.FindControl<ComboBox>("SettingsMobileCategory")!;
        var changedOnly = this.FindControl<CheckBox>("SettingsChangedOnly")!;
        var showChangedOnlyControl = _settingsModel?.ShowChangedOnlyControl == true;
        changedOnly.IsVisible = showChangedOnlyControl;
        var search = this.FindControl<TextBox>("SettingsSearchBox")!;
        var tabs = this.FindControl<TabControl>("SettingsTabs")!;

        SyncMobileCategory();
        tabs.Classes.Set("touch-mobile-tabs", touchNarrow);
        mobileCategory.IsVisible = touchNarrow;
        status.IsVisible = !touchNarrow;
        root.Margin = touchNarrow ? new Avalonia.Thickness(8) : new Avalonia.Thickness(18);

        if (touchNarrow)
        {
            header.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            header.ColumnDefinitions[1].Width = new GridLength(0);
            header.ColumnDefinitions[2].Width = new GridLength(0);
            header.ColumnDefinitions[3].Width = new GridLength(0);
            Grid.SetRow(title, 0); Grid.SetColumn(title, 0); Grid.SetColumnSpan(title, 4);
            Grid.SetRow(mobileCategory, 1); Grid.SetColumn(mobileCategory, 0); Grid.SetColumnSpan(mobileCategory, 4);
            mobileCategory.Margin = new Avalonia.Thickness(0, 6, 0, 0);
            Grid.SetRow(changedOnly, 2); Grid.SetColumn(changedOnly, 0); Grid.SetColumnSpan(changedOnly, 4);
            changedOnly.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            changedOnly.Margin = showChangedOnlyControl ? new Avalonia.Thickness(0, 5, 0, 0) : new Avalonia.Thickness(0);
            Grid.SetRow(search, showChangedOnlyControl ? 3 : 2); Grid.SetColumn(search, 0); Grid.SetColumnSpan(search, 4);
            search.Margin = new Avalonia.Thickness(0, 6, 0, 0);
        }
        else
        {
            header.ColumnDefinitions[0].Width = GridLength.Auto;
            header.ColumnDefinitions[1].Width = GridLength.Auto;
            header.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
            header.ColumnDefinitions[3].Width = new GridLength(280);
            Grid.SetRow(title, 0); Grid.SetColumn(title, 0); Grid.SetColumnSpan(title, 1);
            Grid.SetRow(changedOnly, 0); Grid.SetColumn(changedOnly, 2); Grid.SetColumnSpan(changedOnly, 1);
            changedOnly.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
            changedOnly.Margin = new Avalonia.Thickness(0);
            Grid.SetRow(search, 0); Grid.SetColumn(search, 3); Grid.SetColumnSpan(search, 1);
            search.Margin = new Avalonia.Thickness(0);
        }

        ApplySettingsOutlineLayout(touchNarrow);
    }

    private Control? FindSettingsTarget(string target) =>
        this.FindControl<Control>(SettingsCatalog.ResolveTarget(target)) ??
        this.FindControl<VirtualRcSettingsPanel>("SettingsVirtualRcPanel")?.FindControl<Control>(target);

    private void InitializeTopics()
    {
        var tabs = this.FindControl<TabControl>("SettingsTabs")!;
        var mobile = this.FindControl<ComboBox>("SettingsMobileCategory")!;
        var orderedTabs = SettingsCatalog.Topics.Select(topic => tabs.Items.OfType<TabItem>()
            .Single(tab => Equals(tab.Tag, topic.Id))).ToArray();
        tabs.Items.Clear();
        foreach (var tab in orderedTabs) tabs.Items.Add(tab);
        foreach (var topic in SettingsCatalog.Topics)
        {
            var tab = orderedTabs.Single(t => Equals(t.Tag, topic.Id));
            tab.Bind(HeaderedContentControl.HeaderProperty, this.GetResourceObservable(topic.LabelKey));
            var item = new ComboBoxItem { Tag = topic.Id };
            item.Bind(ContentControl.ContentProperty, this.GetResourceObservable(topic.LabelKey));
            mobile.Items.Add(item);
            var host = this.FindControl<Grid>("Topic_" + topic.Id)!;
            var scroll = this.FindControl<ScrollViewer>("TopicScroll_" + topic.Id)!;
            var jump = new ComboBox { Margin = new Thickness(0, 8, 10, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
            jump.SelectionChanged += TopicSection_SelectionChanged;
            Grid.SetColumnSpan(jump, 2);
            host.Children.Add(jump);
            var list = new StackPanel { Spacing = 3 };
            var heading = new TextBlock { Classes = { "muted" }, Margin = new Thickness(8, 4) };
            heading.Bind(TextBlock.TextProperty, this.GetResourceObservable("SettingsOnThisPage"));
            list.Children.Add(heading);
            var buttons = new Dictionary<string, Button>(StringComparer.Ordinal);
            foreach (var target in topic.Sections)
            {
                var section = SettingsCatalog.Sections.Single(s => s.Target == target);
                var button = new Button { CommandParameter = target, Classes = { "settings-outline-item" } };
                button.Bind(ContentControl.ContentProperty, this.GetResourceObservable(section.LabelKey));
                button.Click += SettingsSectionJump_Click;
                list.Children.Add(button);
                buttons.Add(target, button);
                var choice = new ComboBoxItem { Tag = target };
                choice.Bind(ContentControl.ContentProperty, this.GetResourceObservable(section.LabelKey));
                jump.Items.Add(choice);
            }
            var rail = new Border { Width = 190, Margin = new Thickness(8, 12, 0, 12), Child = list };
            Grid.SetColumn(rail, 1);
            Grid.SetRow(rail, 1);
            host.Children.Add(rail);
            _topics.Add(new TopicNavigation(topic, tab, scroll, rail, jump, buttons));
            scroll.ScrollChanged += (_, _) => UpdateSettingsOutlines();
        }
        _preferenceRows = SettingsCatalog.Sections.Select(s => FindSettingsTarget(s.Target))
            .OfType<Control>().SelectMany(c => c.GetLogicalDescendants().OfType<Grid>())
            .Where(g => g.Classes.Contains("settings-preference-row")).Distinct().ToArray();
        tabs.SelectedItem = orderedTabs[0];
    }

    private void ApplySettingsOutlineLayout(bool touchNarrow)
    {
        var mode = _settingsModel?.SettingsOutlineMode ?? "Auto";
        var showRail = mode != "Hide" && !touchNarrow && (mode == "Show" ? Bounds.Width >= 760 : Bounds.Width >= 980);
        foreach (var topic in _topics)
        {
            var multiple = topic.Buttons.Values.Count(b => b.IsVisible) > 1;
            topic.Rail.IsVisible = multiple && showRail;
            topic.Jump.IsVisible = multiple && !showRail && mode != "Hide";
            topic.Scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }
        UpdateSettingsOutlines();
    }

    private void QueueTopicRefresh()
    {
        if (_topicRefreshQueued) return;
        _topicRefreshQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _topicRefreshQueued = false;
            ApplyTopicVisibility();
        }, DispatcherPriority.Loaded);
    }

    private void ApplyTopicVisibility()
    {
        if (_settingsModel is not { } model) return;
        foreach (var topic in _topics)
        {
            foreach (var target in topic.Topic.Sections)
            {
                var section = SettingsCatalog.Sections.Single(s => s.Target == target);
                var available = SettingsCatalog.IsAvailable(section, model.IsMfd);
                var visible = available && (!model.ShowChangedOnly || SettingsCatalog.SectionChanged(model, target));
                // Keep the log with its enable preference when history is filtered.
                if (target == "SettingsHistoryLogPanel" && model.ShowChangedOnly) visible = model.ChangesHistoryEnabled;
                if (FindSettingsTarget(target) is { } panel) panel.IsVisible = visible;
                topic.Buttons[target].IsVisible = visible;
                foreach (var choice in topic.Jump.Items.OfType<ComboBoxItem>().Where(i => Equals(i.Tag, target))) choice.IsVisible = visible;
            }
            topic.Tab.IsVisible = SettingsSearchIndex.MatchesCategory(topic.Topic.Id, model.SettingsSearchText)
                && topic.Buttons.Values.Any(b => b.IsVisible);
        }
        var mobile = this.FindControl<ComboBox>("SettingsMobileCategory")!;
        foreach (var item in mobile.Items.OfType<ComboBoxItem>())
            item.IsVisible = _topics.Single(t => Equals(t.Topic.Id, item.Tag)).Tab.IsVisible;
        this.FindControl<Border>("SettingsEmptyPanel")!.IsVisible = !_topics.Any(t => t.Tab.IsVisible);
        EnsureVisibleSelection();
        ApplySettingsOutlineLayout(UiPlatform.IsNarrowTouch(Bounds.Width));
    }

    private void SyncMobileCategory()
    {
        var tab = this.FindControl<TabControl>("SettingsTabs")?.SelectedItem as TabItem;
        var mobile = this.FindControl<ComboBox>("SettingsMobileCategory");
        if (mobile is null || tab is null) return;
        var item = mobile.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, tab.Tag));
        if (!ReferenceEquals(mobile.SelectedItem, item)) mobile.SelectedItem = item;
    }

    private void AttachShellDataContexts()
    {
        var main = ConnectionModel;
        this.FindControl<StackPanel>("ConnectionSettings")!.DataContext = main;
        this.FindControl<Grid>("ChangeHistoryPanel")!.DataContext = main?.ChangeHistory;
        var dashboardPreview = this.FindControl<DashboardSurface>("DashboardSettingsPreview");
        if (dashboardPreview is not null)
        {
            dashboardPreview.DataContext = main?.Dashboard;
            dashboardPreview.ShowDeviceBoundaries = _settingsModel?.DashboardShowDeviceBoundaries == true;
        }
    }

    private void AttachSettingsModel()
    {
        if (_settingsModel is not null) _settingsModel.PropertyChanged -= SettingsModelOnPropertyChanged;
        _settingsModel = DataContext as SettingsViewModel;
        if (_settingsModel is not null) _settingsModel.PropertyChanged += SettingsModelOnPropertyChanged;
        var dashboardPreview = this.FindControl<DashboardSurface>("DashboardSettingsPreview");
        if (dashboardPreview is not null) dashboardPreview.ShowDeviceBoundaries = _settingsModel?.DashboardShowDeviceBoundaries == true;
        ApplyTopicVisibility();
    }

    private void SettingsModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        QueueTopicRefresh();
        if (e.PropertyName is nameof(SettingsViewModel.UiTextScalePercent) or nameof(SettingsViewModel.SettingsOutlineMode) or nameof(SettingsViewModel.ShowChangedOnlyControl))
            Dispatcher.UIThread.Post(ApplyResponsiveLayout);
        if (e.PropertyName == nameof(SettingsViewModel.DashboardShowDeviceBoundaries))
        {
            var dashboardPreview = this.FindControl<DashboardSurface>("DashboardSettingsPreview");
            if (dashboardPreview is not null) dashboardPreview.ShowDeviceBoundaries = _settingsModel?.DashboardShowDeviceBoundaries == true;
        }
    }

    private void EnsureVisibleSelection()
    {
        var tabs = this.FindControl<TabControl>("SettingsTabs");
        if (tabs is null) return;
        if (tabs.SelectedItem is not TabItem selected || !selected.IsVisible)
        {
            var first = tabs.Items.OfType<TabItem>().FirstOrDefault(tab => tab.IsVisible);
            if (first is not null) tabs.SelectedItem = first;
        }

        SyncMobileCategory();
    }

    private void SettingsTabs_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // SelectionChanged also bubbles from the settings' own combo boxes.
        if (!ReferenceEquals(e.Source, sender)) return;
        SyncMobileCategory();
        ResetInterfaceScroll();
    }

    private void SettingsList_RequestBringIntoView(object? sender, RequestBringIntoViewEventArgs e)
    {
        // A nested list reveals its selected row after its first layout. Its own
        // ScrollViewer has already handled that request; do not let an unfocused
        // list also pull the entire Interface page down to the selected row.
        // Focus-driven navigation and explicit section/search jumps still scroll.
        if (sender is ListBox { IsKeyboardFocusWithin: false }) e.Handled = true;
    }

    private void ResetInterfaceScroll()
    {
        Dispatcher.UIThread.Post(() =>
        {
            var selected = this.FindControl<TabControl>("SettingsTabs")?.SelectedItem;
            var topic = _topics.FirstOrDefault(t => ReferenceEquals(t.Tab, selected));
            if (topic is not null) topic.Scroll.Offset = default;
            UpdateSettingsOutlines();
        }, DispatcherPriority.Loaded);
    }

    private void SettingsMobileCategory_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string category } }) return;
        SelectTopic(category);
    }

    private void SelectTopic(string id)
    {
        var topic = _topics.FirstOrDefault(t => t.Topic.Id == id);
        if (topic is not null) this.FindControl<TabControl>("SettingsTabs")!.SelectedItem = topic.Tab;
    }

    public void SaveUiLayout()
    {
        if (this.FindControl<TabItem>("ChangesHistoryTab")?.IsVisible == true)
            UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("ChangesHistoryGrid")!, HistoryGridLayoutKey, _settingsStore);
    }

    private void SettingsSearchResult_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SettingsSearchItem result } || _settingsModel is null) return;
        // Clear the category filter before selecting a tab. Otherwise the selected
        // target may be hidden as soon as the search results disappear.
        _settingsModel.SettingsSearchText = string.Empty;
        _settingsModel.SettingsSearchFocused = false;
        _settingsModel.ShowChangedOnly = false;
        ApplyTopicVisibility();
        SelectTopic(result.CategoryId);
        if ((SettingsCatalog.SectionForTarget(result.TargetName) == "SettingsDashboardEditorPanel" &&
            result.TargetName != "SettingsDashboardEditorPanel") ||
            result.TargetName is "Preference_SelectedDashboardTileSpacingChoice" or "Preference_ResetDashboard_Click")
            _settingsModel.BeginDashboardLayoutEdit();
        JumpToSettingsSection(result.TargetName);
    }

    private void SettingsSectionJump_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: string targetName }) JumpToSettingsSection(targetName);
    }

    private void TopicSection_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updatingOutlineSelection || sender is not ComboBox { SelectedItem: ComboBoxItem { Tag: string target } }) return;
        JumpToSettingsSection(target);
    }

    private void JumpToSettingsSection(string targetName)
    {
        var section = SettingsCatalog.SectionForTarget(targetName);
        var topic = SettingsCatalog.TopicForTarget(targetName);
        if (section is null || topic is null) return;
        if (_settingsModel is { } model && !SettingsCatalog.IsAvailable(SettingsCatalog.Sections.First(s => s.Target == section), model.IsMfd)) return;
        if (_settingsModel?.ShowChangedOnly == true && FindSettingsTarget(section)?.IsVisible != true) return;
        SelectTopic(topic.Id);
        Dispatcher.UIThread.Post(() =>
        {
            if (section == "SettingsNativeMapProvidersPanel" && this.FindControl<Border>(section)?.Child is Expander provider)
                provider.IsExpanded = true;
            FindSettingsTarget(targetName)?.BringIntoView();
            UpdateSettingsOutlines();
        }, DispatcherPriority.Loaded);
    }

    private void UpdateSettingsOutlines()
    {
        _updatingOutlineSelection = true;
        try
        {
            foreach (var topic in _topics)
            {
                string? active = null;
                foreach (var target in topic.Topic.Sections)
                {
                    if (!topic.Buttons[target].IsVisible || FindSettingsTarget(target) is not { } panel) continue;
                    active ??= target;
                    if (panel.Bounds.Y <= topic.Scroll.Offset.Y + 48) active = target;
                }
                foreach (var (target, button) in topic.Buttons) button.Classes.Set("active", target == active);
                var choice = topic.Jump.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, active));
                if (!ReferenceEquals(topic.Jump.SelectedItem, choice)) topic.Jump.SelectedItem = choice;
            }
        }
        finally { _updatingOutlineSelection = false; }
    }

    private void ClearSettingsFilters_Click(object? sender, RoutedEventArgs e)
    {
        if (_settingsModel is not { } model) return;
        model.SettingsSearchText = string.Empty;
        model.ShowChangedOnly = false;
        ApplyTopicVisibility();
    }

    private void SettingsFavorite_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SettingsSearchItem result })
            _settingsModel?.ToggleSettingsFavorite(result.TargetName);
    }

    private void SettingsSearch_GotFocus(object? sender, GotFocusEventArgs e)
    {
        if (_settingsModel is not null) _settingsModel.SettingsSearchFocused = true;
    }

    private void SettingsSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _settingsModel is null) return;
        _settingsModel.SettingsSearchText = string.Empty;
        _settingsModel.SettingsSearchFocused = false;
        e.Handled = true;
    }

    private void SettingsSearch_TextChanged(object? sender, TextChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(EnsureVisibleSelection);
    }


    private async void ExportSettings_Click(object? sender, RoutedEventArgs e)
    {
#if VEKTOR_BROWSER_HOST
        if (BrowserFileBridge.SaveTextAsync is not null)
        {
            try
            {
                await BrowserFileBridge.SaveTextAsync($"vektor-companion-settings-{DateTime.Now:yyyyMMdd-HHmm}.json",
                    _settingsStore.ExportAllSettingsJson(), "application/json;charset=utf-8");
                (DataContext as SettingsViewModel)?.ReportSettingsStatus("Application settings exported.");
            }
            catch (Exception) { (DataContext as SettingsViewModel)?.ReportSettingsStatus("Could not export settings."); }
            return;
        }
#endif
        if (TopLevel.GetTopLevel(this) is not { } topLevel) return;
        try
        {
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = UiLanguage.Text("Vektor Companion settings"),
                SuggestedFileName = $"vektor-companion-settings-{DateTime.Now:yyyyMMdd-HHmm}.json",
                DefaultExtension = "json",
                FileTypeChoices =
                [
                    new FilePickerFileType(UiLanguage.Text("Vektor Companion settings")) { Patterns = ["*.json"] }
                ]
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, leaveOpen: true);
            await writer.WriteAsync(_settingsStore.ExportAllSettingsJson());
            await writer.FlushAsync();
            (DataContext as SettingsViewModel)?.ReportSettingsStatus("Application settings exported.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            (DataContext as SettingsViewModel)?.ReportSettingsStatus("Could not export settings.");
        }
    }

    private async void ImportSettings_Click(object? sender, RoutedEventArgs e)
    {
#if VEKTOR_BROWSER_HOST
        if (BrowserFileBridge.PickTextAsync is not null)
        {
            try
            {
                var picked = await BrowserFileBridge.PickTextAsync(".json,application/json");
                if (picked is null) return;
                if (_settingsStore.TryImportAllSettingsJson(picked.Text, out _))
                {
                    _settingsModel?.ReloadDashboardLayouts();
                    _settingsModel?.ReportSettingsStatus("Settings imported. Reload Vektor Companion to apply all settings.");
                }
                else
                    _settingsModel?.ReportSettingsStatus("Could not import settings. The file is not a valid Vektor Companion settings export.");
            }
            catch (Exception) { (DataContext as SettingsViewModel)?.ReportSettingsStatus("Could not import settings."); }
            return;
        }
#endif
        if (TopLevel.GetTopLevel(this) is not { } topLevel) return;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiLanguage.Text("Vektor Companion settings"),
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(UiLanguage.Text("Vektor Companion settings")) { Patterns = ["*.json"] }
                ]
            });
            var file = files.FirstOrDefault();
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
            var json = await reader.ReadToEndAsync();
            if (_settingsStore.TryImportAllSettingsJson(json, out _))
            {
                _settingsModel?.ReloadDashboardLayouts();
                _settingsModel?.ReportSettingsStatus("Settings imported. Restart Vektor Companion to apply all settings.");
            }
            else
                (DataContext as SettingsViewModel)?.ReportSettingsStatus("Could not import settings. The file is not a valid Vektor Companion settings export.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            (DataContext as SettingsViewModel)?.ReportSettingsStatus("Could not import settings. The file is not a valid Vektor Companion settings export.");
        }
    }

    private void RestartIntroTour_Click(object? sender, RoutedEventArgs e) =>
        this.FindAncestorOfType<MainView>()?.ShowIntroTour();

    private void OpenVesselLayout_Click(object? sender, RoutedEventArgs e)
    {
        // Settings and the VSP gear share one shell-level editor instance.
        if (OperatingSystem.IsBrowser()) return;
        this.FindAncestorOfType<MainView>()?.OpenVesselLayoutEditor();
        e.Handled = true;
    }

    private void ClearHistory_Click(object? sender, RoutedEventArgs e)
    {
        ConnectionModel?.ChangeHistory.Clear();
    }

    private void ResetLayout_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ResetUiLayout();
    }

    private void NavigationMoveUp_Click(object? sender, RoutedEventArgs e) =>
        (DataContext as SettingsViewModel)?.MoveSelectedNavigationPage(-1);

    private void NavigationMoveDown_Click(object? sender, RoutedEventArgs e) =>
        (DataContext as SettingsViewModel)?.MoveSelectedNavigationPage(1);

    private void RestoreNavigation_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.RestoreDefaultNavigation();
    }

    private void ParameterSelectedColumnUp_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.MoveSelectedParameterColumn(-1);
    }

    private void ParameterSelectedColumnDown_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.MoveSelectedParameterColumn(1);
    }

    private void ParameterColumnsShowAll_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ShowAllParameterColumns();
    }

    private void ParameterColumnsResetOrder_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ResetParameterColumnOrder();
    }

    private void ParameterColumnsResetWidths_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ResetParameterColumnWidths();
    }

    private void ParameterLayoutReset_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ResetParameterTableLayout();
    }

    public void OpenParameterTableSettings()
    {
        if (DataContext is SettingsViewModel model)
        {
            model.ShowChangedOnly = false;
            model.ReloadParameterColumnSettings();
        }
        if (_settingsModel is { } settings) settings.SettingsSearchText = string.Empty;
        ApplyTopicVisibility();
        SelectTopic("workspaces");
        Dispatcher.UIThread.Post(() => this.FindControl<Border>("SettingsParameterTablePanel")?.BringIntoView(), DispatcherPriority.Loaded);
    }

    public void OpenDashboardLayoutSettings()
    {
        if (_settingsModel is not { } model) return;
        model.SettingsSearchText = string.Empty;
        model.ShowChangedOnly = false;
        ApplyTopicVisibility();
        JumpToSettingsSection("SettingsDashboardPanel");
    }

    private void EditDashboardLayout_Click(object? sender, RoutedEventArgs e) => _settingsModel?.BeginDashboardLayoutEdit();

    private void CompleteDashboardLayout_Click(object? sender, RoutedEventArgs e) => _settingsModel?.CompleteDashboardLayoutEdit();

    private void CancelDashboardLayout_Click(object? sender, RoutedEventArgs e) => _settingsModel?.CancelDashboardLayoutEdit();

    private void DuplicateDashboardLayout_Click(object? sender, RoutedEventArgs e) => _settingsModel?.SaveDashboardLayoutName(duplicate: true);

    private void RenameDashboardLayout_Click(object? sender, RoutedEventArgs e) => _settingsModel?.SaveDashboardLayoutName(duplicate: false);

    private void ResetDashboard_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.ResetDashboardLayout();
    }

    private void AddDashboardTile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.AddDashboardTile();
    }

    private void AddDashboardTileType_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: string id } && DataContext is SettingsViewModel model)
            model.AddDashboardTile(id);
    }

    private void RemoveDashboardTile_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: DashboardTileSettingsViewModel tile } && DataContext is SettingsViewModel model)
            model.RemoveDashboardTile(tile);
    }

    private void DashboardTileUp_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: DashboardTileSettingsViewModel tile } && DataContext is SettingsViewModel model)
            model.MoveDashboardTile(tile, -1);
    }

    private void DashboardTileDown_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: DashboardTileSettingsViewModel tile } && DataContext is SettingsViewModel model)
            model.MoveDashboardTile(tile, 1);
    }

    private void SaveMapProvider_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel model) model.SaveMapProvider();
    }

    private void SettingsCacheArea_Click(object? sender, RoutedEventArgs e)
    {
        this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.OpenDpCacheAreaFromSettings();
    }

    private void SettingsManageCache_Click(object? sender, RoutedEventArgs e)
    {
        this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.OpenDpManageCacheFromSettings();
    }

    private MainWindowViewModel? ConnectionModel =>
        this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.DataContext as MainWindowViewModel;

    private void ConnectionPorts_DropDownOpened(object? sender, EventArgs e) => ConnectionModel?.RefreshPorts();

    private async void ConnectionToggle_Click(object? sender, RoutedEventArgs e)
    {
        if (ConnectionModel is { } model) await model.ToggleConnectionAsync();
    }

    private async void ConnectionRefresh_Click(object? sender, RoutedEventArgs e)
    {
        if (ConnectionModel is { } model) await model.RefreshParametersAsync();
    }
}
