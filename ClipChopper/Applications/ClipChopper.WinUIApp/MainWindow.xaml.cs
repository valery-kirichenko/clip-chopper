using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Configuration;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.Interop;
using CommunityToolkit.WinUI.Helpers;
using FlyleafLib;
using FlyleafLib.MediaPlayer;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Windows.Storage;
using Windows.Graphics;
using WinRT.Interop;
using Microsoft.Windows.Storage.Pickers;
using Windows.UI.ViewManagement;
using Color = Windows.UI.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Drawing;
using Windows.ApplicationModel.DataTransfer;
using System.IO;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using System.Threading.Tasks;
using System.Threading;
using CommunityToolkit.WinUI.Controls;
using Point = Windows.Foundation.Point;
using Size = Windows.Foundation.Size;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace ClipChopper.WinUIApp;

/// <summary>
/// An empty window that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class MainWindow : Window, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private readonly AdvancedSavePreferences _preferences;
    private readonly EncoderCheck _encoders;
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private readonly SettingsFile _settingsFile;
    private AdvancedSaveWindow? _advancedSaveWindow;
    private SettingsWindow? _settingsWindow;
    private ClipExport? _previewExport;
    private ExportSession? _activeExport;
    private bool _closePending;
    private WindowSettings? _placement;
    private bool _closing;
    private bool CanUpdateSaveControls => !_closing && Content.XamlRoot != null;

    public Player Player { get; set; }
    UISettings settings = new();
    SymbolIcon iconPlay = new SymbolIcon(Symbol.Play);
    SymbolIcon iconPause = new SymbolIcon(Symbol.Pause);
    private readonly ClipOpenState _clip = new();
    private SelectionRectangle? _selectionRectangle;
    public ObservableCollection<AudioTrack> AudioTracks => _clip.AudioTracks;
    private FileInfo? SelectedFile => _clip.Source?.File;
    private DirectoryInfo? _selectedFolder;
    private double savedWidth;

    private DirectoryInfo? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            _selectedFolder = value;
            if (_selectedFolder != null)
            {
                _settingsFile.TrySavePreviousPath(_selectedFolder.FullName);

                RefreshFolder();
            }
        }
    }

    private SortAttributeEnum _sortAttribute;

    private SortAttributeEnum SortAttribute
    {
        get { return _sortAttribute; }
        set
        {
            if (_sortAttribute == value) return;
            _sortAttribute = value;
            _settingsFile.TrySaveSortAttribute(value);

            RefreshFolder();
        }
    }

    public bool NameSortProperty
    {
        get { return SortAttribute == SortAttributeEnum.Name; }
        set
        {
            if (value) SortAttribute = SortAttributeEnum.Name;
        }
    }

    public bool DateSortProperty
    {
        get { return SortAttribute == SortAttributeEnum.Date; }
        set
        {
            if (value) SortAttribute = SortAttributeEnum.Date;
        }
    }

    public bool SizeSortProperty
    {
        get { return SortAttribute == SortAttributeEnum.Size; }
        set
        {
            if (value) SortAttribute = SortAttributeEnum.Size;
        }
    }

    private SortKindEnum _sortKind;

    private SortKindEnum SortKind
    {
        get { return _sortKind; }
        set
        {
            if (_sortKind == value) return;
            _sortKind = value;
            _settingsFile.TrySaveSortKind(value);

            RefreshFolder();
        }
    }

    public bool AscendingSortProperty
    {
        get { return SortKind == SortKindEnum.Ascending; }
        set
        {
            if (value) SortKind = SortKindEnum.Ascending;
        }
    }

    public bool DescendingSortProperty
    {
        get { return SortKind == SortKindEnum.Descending; }
        set
        {
            if (value) SortKind = SortKindEnum.Descending;
        }
    }

    private readonly EditorSession _editor;

    private readonly LaunchOptions _launchOptions;

    internal MainWindow(LaunchOptions launchOptions, SettingsFile settingsFile, AppSettings appSettings, string ffmpegFolder)
    {
        var user = appSettings.UserSettings;
        _launchOptions = launchOptions;
        _settingsFile = settingsFile;
        _editor = new EditorSession(user.Editor, settingsFile);
        _preferences = new AdvancedSavePreferences(appSettings, settingsFile);
        _sortAttribute = user.Files.SortBy;
        _sortKind = user.Files.Order;

        Config config = new Config();
        Color color = ((SolidColorBrush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"]).Color;
        config.Video.BackColor = (System.Windows.Media.Color)ColorConverter.ConvertFromString(color.ToHex());
        config.Playback.AutoPlay = false;
        config.Video.AllowProfileMismatch = true;
        Player = new Player(config);
        Player.Audio.Volume = _launchOptions.UiTest ? 0 : user.Editor.StartupVolume;
        Player.PropertyChanged += Player_PropertyChanged;
        Player.OpenCompleted += Player_OpenCompleted;


        this.InitializeComponent();
        FilesColumn.Width = new GridLength(user.Editor.FilesPaneWidth);
        RootGrid.SizeChanged += (_, args) =>
        {
            var available = Math.Max(0, args.NewSize.Width - GridSplitter.MinWidth);
            FilesColumn.MaxWidth = available - Math.Min(available / 2, EditorDefaults.MinimumWindowWidth);
        };
        // A window on the hidden desktop can open a clip without an activation event.
        Bindings.Initialize();
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                FolderCommands.IsOpen = false;
                _editor.Deactivate();
                UpdateSeeking();
            }
        };
        CropButton.Checked += (_, _) => _advancedSaveWindow?.ShowCrop(true);
        CropButton.Unchecked += (_, _) => _advancedSaveWindow?.ShowCrop(false);
        DefaultTitleBar.Title = AppConstants.ProductName;
        if (_launchOptions.UiTest)
        {
            // Keep the normal track colors, but disconnect the slider from the player.
            VolumeSlider.ClearValue(Slider.ValueProperty);
            VolumeSlider.PointerWheelChanged -= VolumeSlider_PointerWheelChanged;
            VolumeSlider.IsHitTestVisible = false;
            ExposeMuteState();
            Player.Audio.PropertyChanged += Audio_PropertyChanged;
        }

        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(DefaultTitleBar);
        RestoreWindow(appSettings.WindowSettings);
        var candidates = _launchOptions.UiTest ? VideoSettings.SoftwareEncoders : VideoSettings.Encoders;
        _encoders = new EncoderCheck(ffmpegFolder, candidates);
        Closed += (_, _) =>
        {
            _closing = true;
            _activeExport?.Detach();
            _encoders.Dispose();
            _settingsWindow?.Close();
            _advancedSaveWindow?.Close();
        };

        AudioTracks.CollectionChanged += AudioTracks_CollectionChanged;

        settings.ColorValuesChanged += Listener_ThemeChanged;
        RootGrid.DataContext = this;

        //GridSplitter.Element = new TextBlock
        //{
        //    FontFamily = new FontFamily("Segoe MDL2 Assets"),
        //    HorizontalAlignment = HorizontalAlignment.Center,
        //    VerticalAlignment = VerticalAlignment.Center,
        //    Text = "\xE784",
        //};

        KeyboardAccelerator ka1 = new KeyboardAccelerator();
        ka1.Key = (VirtualKey)EditorDefaults.PreviousFrameKey;
        SeekFrameBackwardButton.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        SeekFrameBackwardButton.KeyboardAccelerators.Add(ka1);

        KeyboardAccelerator ka2 = new KeyboardAccelerator();
        ka2.Key = (VirtualKey)EditorDefaults.NextFrameKey;
        SeekFrameForwardButton.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        SeekFrameForwardButton.KeyboardAccelerators.Add(ka2);

        if (Directory.Exists(user.Files.PreviousPath))
        {
            _selectedFolder = new DirectoryInfo(user.Files.PreviousPath);
            RefreshFolder();
        }
    }

    private void AudioTracks_CollectionChanged(object? sender,
        System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        AudioTrackSelector.Width = Double.NaN;
        double maxWidth = 0;
        TextBlock textBlock = new();
        foreach (var track in AudioTracks)
        {
            textBlock.Text = track.Name;
            textBlock.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
            if (textBlock.DesiredSize.Width > maxWidth)
            {
                maxWidth = textBlock.DesiredSize.Width;
            }
        }

        AudioTrackSelector.Width = maxWidth > 0 ? maxWidth + EditorDefaults.AudioTrackPadding : Double.NaN;
    }

    private void Player_OpenCompleted(object? sender, OpenCompletedArgs e)
    {
        if (e.IsSubtitles)
        {
            return;
        }

        if (!e.Success)
        {
            if (Player.WasOpenCancelled(e))
            {
                App.Operations.Cancelled(Operation.FileOpen);
            }
            else
            {
                App.Operations.Failed(Operation.FileOpen, FailureReason.Player);
            }
            return;
        }

        App.Operations.Succeeded(Operation.FileOpen);
        var version = _clip.Version;
        DispatcherQueue.TryEnqueue(async () =>
        {
            if (_closing || version != _clip.Version || !Player.CanPlay || SelectedFile is not { } source ||
                !source.FullName.Equals(e.Url, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            InitializeClip();
            if (Player.Audio.Streams.Count > 0)
            {
                var indices = Player.Audio.Streams.Select(stream => stream.CodecID == Flyleaf.FFmpeg.AVCodecID.None ? (int?)null : stream.StreamIndex).ToArray();
                await _clip.LoadAudioTracksAsync(AudioMetadataReader.ReadAsync(source.FullName), indices);
                if (!_closing && version == _clip.Version)
                {
                    AudioTrackSelector.SelectedIndex = 0;
                }
            }
        });
    }

    private void InitializeClip()
    {
        if (_launchOptions.UiTest)
        {
            ExposeMuteState();
        }

        _clip.StartRange(Player.Duration).PropertyChanged += Fragment_PropertyChanged;
        UpdateFragmentRange();
        _selectionRectangle =
            new SelectionRectangle(new Point(0, 0), new Point(Player.Video.Width, Player.Video.Height));
        _selectionRectangle.PropertyChanged += SelectionRectangle_PropertyChanged;
        RenderSelectionRectangle();

        UpdateSeeking();
    }

    private void Fragment_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _advancedSaveWindow?.InvalidatePreview();
        UpdateFragmentRange();
    }

    private void UpdateFragmentRange()
    {
        if (_clip.Range is not { } fragment || !Player.CanPlay)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_closing || _clip.Range != fragment)
            {
                return;
            }

            var width = Math.Min(FragmentRangeBackground.ActualWidth,
                (fragment.Stop - fragment.Start) * FragmentRangeBackground.ActualWidth / fragment.Duration);
            var marginValue = Math.Min(FragmentRangeBackground.ActualWidth - width,
                fragment.Start * FragmentRangeBackground.ActualWidth / fragment.Duration);
            FragmentRange.Width = width;
            var margin = FragmentRange.Margin;
            margin.Left = marginValue;
            FragmentRange.Margin = margin;
            ExportStatus.ShowSelection(fragment);
            if (_launchOptions.ExposeRange)
            {
                var startMs = (int)(fragment.Start / TimeSpan.TicksPerMillisecond);
                var stopMs = (int)(fragment.Stop / TimeSpan.TicksPerMillisecond);
                AutomationProperties.SetItemStatus(SeekSlider, FormattableString.Invariant($"start={startMs};stop={stopMs}"));
            }
        });
    }

    private void Audio_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Player.Audio.Mute) || e.PropertyName == nameof(Player.Audio.Volume))
        {
            DispatcherQueue.TryEnqueue(ExposeMuteState);
        }
    }

    private void ExposeMuteState()
    {
        var silent = Player.Audio.Mute || Player.Audio.Volume == 0;
        AutomationProperties.SetItemStatus(VolumeSlider, silent ? "Muted" : "NotMuted");
    }

    private void Player_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        PlayButton.Content = e.PropertyName switch
        {
            nameof(Player.Status) => Player.Status == Status.Paused ? iconPlay : iconPause,
            _ => PlayButton.Content
        };
    }

    private void RestoreWindow(WindowSettings? saved)
    {
        var window = AppWindow;
        var display = saved == null
            ? DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Primary)
            : DisplayArea.GetFromRect(new RectInt32(saved.X, saved.Y, saved.Width, saved.Height), DisplayAreaFallback.Primary);
        // WorkArea already includes the display offset, which can be negative.
        var work = display.WorkArea;

        var handle = WindowNative.GetWindowHandle(this);
        int dpi = GetDpiForWindow(handle);
        window.MoveAndResize(EditorWindowBounds.Fit(saved, work, dpi));
        // Moving to a different display can change the DPI and the size Windows assigns.
        int targetDpi = GetDpiForWindow(handle);
        if (targetDpi != dpi)
        {
            window.MoveAndResize(EditorWindowBounds.Fit(saved, work, targetDpi));
        }

        var presenter = (OverlappedPresenter)window.Presenter;
        var normalBounds = ReadNormalBounds();
        _placement = normalBounds;
        if (saved?.Maximized == true)
        {
            _placement = normalBounds with { Maximized = true };
            presenter.Maximize();
        }

        window.Changed += (_, _) => RememberPlacement();
        window.Closing += async (_, args) =>
        {
            if (_closing)
            {
                return;
            }
            if (_activeExport is not { } session)
            {
                RememberPlacement();
                StartClosing();
                return;
            }

            args.Cancel = true;
            if (presenter.State == OverlappedPresenterState.Minimized)
            {
                presenter.Restore(false);
            }
            if (session.IsChoosing || _closePending)
            {
                return;
            }
            // The previous dialog can still be closing after Finish and close.
            _closePending = true;
            await _dialogGate.WaitAsync();
            _closePending = false;
            try
            {
                if (session == _activeExport && CanUpdateSaveControls)
                {
                    // The modal overlay alone still lets UI Automation invoke editor commands.
                    EditorSurface.IsEnabled = false;
                    await session.AskBeforeClosingAsync();
                }
            }
            finally
            {
                if (CanUpdateSaveControls)
                {
                    EditorSurface.IsEnabled = true;
                }
                _dialogGate.Release();
            }
        };

        WindowSettings ReadNormalBounds()
        {
            var position = window.Position;
            var size = window.Size;
            return new WindowSettings(position.X, position.Y,
                Math.Max(size.Width, EditorDefaults.MinimumWindowWidth),
                Math.Max(size.Height, EditorDefaults.MinimumWindowHeight),
                GetDpiForWindow(handle), false);
        }

        void RememberPlacement()
        {
            if (presenter.State == OverlappedPresenterState.Restored)
            {
                normalBounds = ReadNormalBounds();
                _placement = normalBounds;
            }
            else if (presenter.State == OverlappedPresenterState.Maximized)
            {
                // A smaller display must not shrink the original bounds on the return trip.
                var area = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
                int currentDpi = GetDpiForWindow(handle);
                var bounds = EditorWindowBounds.Fit(normalBounds, area, currentDpi);
                _placement = new WindowSettings(bounds.X, bounds.Y, bounds.Width, bounds.Height, currentDpi, true);
            }
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int GetDpiForWindow(nint window);

    private void Listener_ThemeChanged(UISettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                var color =
                    ((SolidColorBrush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"]).Color;
                Player.Config.Video.BackColor =
                    (System.Windows.Media.Color)ColorConverter.ConvertFromString(color.ToHex());
            });
    }

    private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        FolderPicker openPicker = new(AppWindow.Id);

        openPicker.SuggestedStartLocation = PickerLocationId.VideosLibrary;

        var folder = await openPicker.PickSingleFolderAsync();
        if (folder == null)
        {
            return;
        }

        SelectedFolder = new DirectoryInfo(folder.Path);
    }

    private async void DirectoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count < 1)
        {
            return;
        }

        if (e.AddedItems[0] is not VideoFile video)
        {
            return;
        }

        var newFile = video.File;
        newFile.Refresh();
        if (!newFile.Exists)
        {
            App.Operations.Failed(Operation.FileOpen, FailureReason.MissingFile);
            var dialog = new ContentDialog()
            {
                Title = "Error",
                Content = "Selected file does not exist",
                CloseButtonText = "Ok",
            };
            await ShowDialogAsync(dialog);
            RefreshFolder();
            return;
        }

        if (newFile.FullName.Equals(SelectedFile?.FullName))
        {
            return;
        }

        SelectFile(video);
        Player.OpenAsync(newFile.FullName);
    }

    private void SelectFile(VideoFile? source)
    {
        ExportStatus.ResetSelection(source != null);
        _previewExport = null;
        _advancedSaveWindow?.InvalidatePreview();
        _clip.Select(source);
        _selectionRectangle = null;
        SelectionRectangle.Width = 0;
        SelectionRectangle.Height = 0;
        FragmentRange.Width = 0;
        if (_launchOptions.ExposeRange)
        {
            AutomationProperties.SetItemStatus(SeekSlider, string.Empty);
        }
        _preferences.SelectTracks([]);
    }

    /// <summary>
    /// Opens a file from the launch options and shows its folder in the list.
    /// It does not save the folder as PreviousPath.
    /// </summary>
    public void OpenFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || VideoFile.FromFile(new FileInfo(path)) is not { } source)
        {
            App.Operations.Failed(Operation.FileOpen, FailureReason.UnsupportedFile);
            return;
        }

        SelectFile(source);
        _selectedFolder = source.File.Directory;
        RefreshFolder();
        Player.OpenAsync(source.File.FullName);
    }

    private void StartFragmentButton_Click(object sender, RoutedEventArgs e)
    {
        _clip.Range?.Start = Player.CurTime;
    }

    private void EndFragmentButton_Click(object sender, RoutedEventArgs e)
    {
        _clip.Range?.Stop = Player.CurTime;
    }

    private async void EditMarksButton_Click(object sender, RoutedEventArgs e)
    {
        if (_clip.Range is { } fragment)
        {
            await ShowDialogAsync(new EditMarksDialog(fragment));
        }
    }

    private void FragmentRangeBackground_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateFragmentRange();
    }

    private void AudioTrackSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count < 1)
        {
            return;
        }

        Player.Open(Player.Audio.Streams[(int)AudioTrackSelector.SelectedValue]);
    }

    private void SeekFrameBackwardButton_Click(object sender, RoutedEventArgs e)
    {
        Player.ShowFramePrev();
        // Workaround for the Flyleaf bug: ShowFramePrev does not restore normal playback direction
        Player.ReversePlayback = false;
    }

    private async void TakeSnapshotButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedFile is not { } source)
        {
            return;
        }

        var savePicker = new FileSavePicker(AppWindow.Id);
        savePicker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        savePicker.SuggestedFileName = source.Name;
        savePicker.FileTypeChoices.Add("PNG image", new List<string>() { ".png" });
        savePicker.FileTypeChoices.Add("JPG image", new List<string>() { ".jpg" });
        savePicker.FileTypeChoices.Add("BMP image", new List<string>() { ".bmp" });
        var file = await savePicker.PickSaveFileAsync();
        if (file != null)
        {
            Player.TakeSnapshotToFile(file.Path);
        }
    }


    private async Task ShowDialogAsync(ContentDialog dialog)
    {
        // A file can disappear while a save runs. WinUI allows one dialog per window.
        await _dialogGate.WaitAsync();
        try
        {
            if (!_closing && Content.XamlRoot is { } root)
            {
                dialog.XamlRoot = root;
                await dialog.ShowAsync();
            }
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    private Task ShowEncoderErrorAsync(string encoder, bool trimmed, ClipExport export)
    {
        var missingCropEncoder = !trimmed && export.RequiresCropEncoder && encoder == EditorDefaults.CropEncoder;
        var message = new TextBlock
        {
            Text = _encoders.Failure ?? $"The encoder {encoder} is unavailable. " + (missingCropEncoder
                ? "Turn off Crop or re-check encoders in Advanced Save."
                : "In Advanced Save, choose another encoder, select Keep as is or re-check encoders."),
            TextWrapping = TextWrapping.Wrap,
        };
        AutomationProperties.SetAutomationId(message, "EncoderError");
        var dialog = new ContentDialog
        {
            Title = trimmed ? "The trim is safe. Cannot save the share copy." : "Cannot save this clip",
            Content = message,
            CloseButtonText = "Close",
        };
        return ShowDialogAsync(dialog);
    }

    private async Task<PickedFile?> PickSaveFileAsync(VideoFile source, ClipExport export)
    {
        var picker = new FileSavePicker(AppWindow.Id)
        {
            SuggestedStartLocation = PickerLocationId.VideosLibrary,
            SuggestedFileName = export.SuggestedName,
        };
        foreach (var extension in export.FileTypes)
        {
            var same = export.Mode != SaveMode.ShareOnly && extension == source.Extension;
            picker.FileTypeChoices.Add(same ? "Keep as is" : $"{extension.Label} video", [extension.Suffix]);
        }

        var result = await picker.PickSaveFileAsync();
        return result == null ? null : new PickedFile(result.Path);
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e) => await SaveAsync(saveAs: false);

    private async void SaveAs_Click(object sender, RoutedEventArgs e) => await SaveAsync(saveAs: true);

    private Task<ExportPreview> PreviewAsync()
    {
        if (!SaveAction.IsEnabled || _clip.Source is not { } video || _clip.Range is not { } fragment)
        {
            throw new InvalidOperationException("Open a recording and wait for any active save to finish.");
        }

        _previewExport = new ClipExport(video, _preferences.Settings, CropButton.IsChecked == true, _encoders, App.Operations);
        return _previewExport.PreviewAsync(EncodingRange.FromSelection(fragment), ReadStreams(), ReadCrop());
    }

    private async Task SaveAsync(bool saveAs)
    {
        if (!CanUpdateSaveControls || !SaveAction.IsEnabled || _clip.Source is not { } video || _clip.Range is not { } fragment)
        {
            return;
        }

        var settings = _preferences.Settings;
        var cropping = CropButton.IsChecked == true;
        var export = !saveAs && _previewExport?.Matches(video, settings, cropping) == true
            ? _previewExport
            : new ClipExport(video, settings, cropping, _encoders, App.Operations);

        SaveAction.IsEnabled = false;
        SaveAsMenuItem.IsEnabled = false;
        ExportStatus.ClearNotice();
        try
        {
            var range = EncodingRange.FromSelection(fragment);
            var crop = ReadCrop();

            async Task<bool> CanSaveAsync()
            {
                var check = export.UnavailableEncoderAsync();
                if (!check.IsCompleted)
                {
                    ExportStatus.ShowProgress("Checking encoders…", null, string.Empty);
                }
                var missing = await check;
                if (CanUpdateSaveControls)
                {
                    ExportStatus.EndProgress();
                }
                if (!CanUpdateSaveControls || _clip.Source != video || _clip.Range != fragment ||
                    settings != _preferences.Settings || cropping != (CropButton.IsChecked == true) ||
                    range != EncodingRange.FromSelection(fragment) || crop != ReadCrop())
                {
                    App.Operations.Cancelled(Operation.Save);
                    return false;
                }
                if (missing == null)
                {
                    return true;
                }

                App.Operations.Failed(Operation.Save, FailureReason.EncoderUnavailable);
                await ShowEncoderErrorAsync(missing, trimmed: false, export);
                return false;
            }

            PickedFile? selection = null;
            if (saveAs)
            {
                if (!await CanSaveAsync() || !CanUpdateSaveControls)
                {
                    return;
                }

                selection = await PickSaveFileAsync(video, export);
                if (selection == null || !CanUpdateSaveControls)
                {
                    App.Operations.Cancelled(Operation.Save);
                    return;
                }
            }
            if (!await CanSaveAsync() || !CanUpdateSaveControls)
            {
                return;
            }

            _previewExport = null;
            var session = new ExportSession(ExportStatus, export);
            _activeExport = session;
            var result = await session.RunAsync(range, ReadStreams(), crop, selection);
            _activeExport = null;
            if (!CanUpdateSaveControls)
            {
                return;
            }
            if (session.CloseAfterSave)
            {
                StartClosing();
                Close();
                return;
            }

            _advancedSaveWindow?.InvalidatePreview();
            if (result.Cancelled)
            {
                ExportStatus.ShowCancellation(_clip.Source == video ? null : video.Name, result.TrimPath);
            }
            if (result.UnavailableEncoder is { } encoder)
            {
                await ShowEncoderErrorAsync(encoder, result.TrimPath != null, export);
            }
            else if (result.Error is { } log)
            {
                await ShowSaveErrorAsync(export.Mode, result.TrimPath != null, log);
            }
            else if (session.CancellationError is { } cancellationError)
            {
                await ShowDialogAsync(new ContentDialog
                {
                    Title = "Error during cancellation",
                    Content = cancellationError,
                    CloseButtonText = "Close",
                });
            }
            if (CanUpdateSaveControls && result.HistoryWarning is { } warning)
            {
                var message = new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap };
                AutomationProperties.SetAutomationId(message, "SaveHistoryWarning");
                await ShowDialogAsync(new ContentDialog
                {
                    Title = "Could not update save history",
                    Content = message,
                    CloseButtonText = "Close",
                });
            }
        }
        catch (Exception exception)
        {
            App.Operations.Failed(Operation.Save, exception);
            _activeExport = null;
            if (CanUpdateSaveControls)
            {
                ExportStatus.EndProgress();
                await ShowSaveErrorAsync(export.Mode, false, exception.Message);
            }
        }
        finally
        {
            // A cancelled picker can resume here while WinUI drains the dispatcher queue.
            if (CanUpdateSaveControls)
            {
                SaveAsMenuItem.IsEnabled = true;
                SaveAction.IsEnabled = true;
            }
        }
    }

    private CropRegion? ReadCrop() => CropButton.IsChecked == true && _selectionRectangle is { } area
        ? new CropRegion(area.Width, area.Height, area.TopLeft.X, area.TopLeft.Y,
            Player.VideoDemuxer.VideoStream.ColorSpace == ColorSpace.BT2020)
        : null;

    private ClipStreams ReadStreams() => new(
        Player.Video.Streams.Select(stream => stream.StreamIndex).ToArray(),
        Player.Audio.Streams.Select(stream => stream.StreamIndex).ToArray(),
        Player.Subtitles.Streams.Select(stream => stream.StreamIndex).ToArray(),
        Player.MainDemuxer.DataStreams.Select(stream =>
            new DataTrack(stream.StreamIndex, stream.CodecID == Flyleaf.FFmpeg.AVCodecID.BinData)).ToArray());

    private Task ShowSaveErrorAsync(SaveMode mode, bool trimmed, string log)
    {
        var dialog = new EncodingErrorContentDialog
        {
            ViewModel =
            {
                ErrorText = trimmed ? "The trim is safe. The share copy failed."
                    : mode == SaveMode.ShareOnly ? "Could not save the compressed video." : "Could not save the trim.",
                Log = log,
            },
        };
        return ShowDialogAsync(dialog);
    }

    private void StartClosing()
    {
        _closing = true;
        if (_placement != null)
        {
            _settingsFile.TrySaveWindow(_placement);
        }
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshFolder();
    }

    private async void RefreshFolder()
    {
        if (SelectedFolder == null)
        {
            return;
        }

        DirectoryList.ItemsSource = VideoFile.InFolder(SelectedFolder, SortAttribute, SortKind).ToArray();
        SelectedFile?.Refresh();
        if (SelectedFile != null && !SelectedFile.Exists)
        {
            SelectFile(null);
        }

        if (SelectedFile != null && (SelectedFile.Directory?.FullName.Equals(SelectedFolder.FullName) ?? false))
        {
            DirectoryList.SelectedIndex = DirectoryList.Items
                .TakeWhile(x => !SelectedFile.FullName.Equals(((VideoFile)x).File.FullName)).Count();
        }
    }

    private async void Grid_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var items = await e.DataView.GetStorageItemsAsync();
        if (items == null || items.Count <= 0)
        {
            return;
        }

        switch (items[0])
        {
            case StorageFile file when !string.IsNullOrWhiteSpace(file.Path):
                var source = VideoFile.FromFile(new FileInfo(file.Path));
                if (source?.File.Directory is not { } folder)
                {
                    App.Operations.Failed(Operation.FileOpen, FailureReason.UnsupportedFile);
                    return;
                }

                SelectFile(source);
                SelectedFolder = folder;
                Player.OpenAsync(source.File.FullName);
                break;
            case StorageFolder droppedFolder:
                SelectedFolder = new DirectoryInfo(droppedFolder.Path);
                break;
        }
    }

    private void Grid_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "Open";
    }


    private void AdvancedSave_Click(object sender, RoutedEventArgs e)
    {
        if (_advancedSaveWindow == null)
        {
            _advancedSaveWindow = new AdvancedSaveWindow(_preferences, AudioTracks, _encoders, PreviewAsync);
            _advancedSaveWindow.ShowCrop(CropButton.IsChecked == true);
            _advancedSaveWindow.Closed += (_, _) => _advancedSaveWindow = null;
        }

        ShowSecondaryWindow(_advancedSaveWindow, EditorDefaults.AdvancedSaveWidth, EditorDefaults.AdvancedSaveHeight);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_preferences, _editor);
            _settingsWindow.PreferencesReset += ApplyDefaults;
            _settingsWindow.SeekingChanged += UpdateSeeking;
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }

        ShowSecondaryWindow(_settingsWindow, EditorDefaults.SettingsWidth, EditorDefaults.SettingsHeight);
    }

    private void ApplyDefaults(UserSettings defaults)
    {
        _advancedSaveWindow?.Close();
        _previewExport = null;
        MicaKind.IsChecked = false;
        UpdateSeeking();
        if (_sortAttribute != defaults.Files.SortBy || _sortKind != defaults.Files.Order)
        {
            _sortAttribute = defaults.Files.SortBy;
            _sortKind = defaults.Files.Order;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

            // The folder may be offline. Keep the loaded clip and its marks.
            var selected = DirectoryList.SelectedItem;
            var files = VideoFile.Sort(DirectoryList.Items.Cast<VideoFile>(), _sortAttribute, _sortKind).ToArray();
            DirectoryList.SelectionChanged -= DirectoryList_SelectionChanged;
            try
            {
                DirectoryList.ItemsSource = files;
                DirectoryList.SelectedItem = selected;
            }
            finally
            {
                DirectoryList.SelectionChanged += DirectoryList_SelectionChanged;
            }
        }
    }

    private void ShowSecondaryWindow(Window window, int width, int height)
    {
        SecondaryWindowPlacement.PlaceOnDisplay(
            window.AppWindow,
            DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest),
            RootGrid.XamlRoot.RasterizationScale,
            width,
            height
        );

        if (_launchOptions.UiTest)
        {
            NoActivateWindow.Show(window);
        }
        else
        {
            window.Activate();
        }
    }

    private void VolumeSlider_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        // There's probably a better way to differentiate between mouse scroll wheel (for which we want to do increments of 5 for each wheel step)
        // and touch pad input (we want smooth increase of volume slider), but for now it is what it is
        // TBH, I don't even know if this event will fire for touch pad two finger scrolling
        int newVolume = Player.Audio.Volume + e.GetCurrentPoint((UIElement)sender).Properties.MouseWheelDelta / EditorDefaults.WheelDeltaPerVolumeStep;
        Player.Audio.Volume = Math.Max(Math.Min(newVolume, Player.Config.Audio.VolumeMax), 0);
    }

    private void MicaKind_IsCheckedChanged(object sender, RoutedEventArgs e)
    {
        MicaBackdrop.Kind = MicaKind.IsChecked == true
            ? Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt
            : Microsoft.UI.Composition.SystemBackdrops.MicaKind.Base;
    }

    private async void DirectoryList_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        var fileInfo = ((VideoFile)e.Items.First()).File;
        var file = await StorageFile.GetFileFromPathAsync(fileInfo.FullName);
        e.Data.SetStorageItems(new[] { file });
    }

    private async void DirectoryList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs e)
    {
        if (e.DropResult == DataPackageOperation.Move)
        {
            RefreshFolder();
        }

        if (e.DropResult == DataPackageOperation.None)
        {
            await Task.Delay(EditorDefaults.DropRefreshDelayMs);
            var draggedFile = ((VideoFile)e.Items.First()).File;
            draggedFile.Refresh();
            if (!draggedFile.Exists)
            {
                RefreshFolder();
            }
        }
    }

    private void Grid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Shift)
        {
            _editor.SetShift(true);
            UpdateSeeking();
        }
    }

    private void Grid_KeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Shift)
        {
            _editor.SetShift(false);
            UpdateSeeking();
        }
    }

    private void UpdateSeeking()
    {
        Player.Config.Playback.SeekAccurate = _editor.SeekPrecisely(TimeSpan.FromTicks(Player.Duration));
    }

    private void Canvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (CropButton.IsChecked != true)
        {
            return;
        }

        var position = e.GetCurrentPoint(sender as UIElement);
        double videoPositionX;
        double videoPositionY;
        double renderPositionX;
        double renderPositionY;

        var hostRatio = FlyleafHost.ActualSize.X / FlyleafHost.ActualSize.Y;
        var videoRatio = Player.Video.AspectRatio.Value;
        if (hostRatio > videoRatio) // Pillar-boxed
        {
            renderPositionY = Math.Max(0, position.Position.Y);
            renderPositionX = Math.Max(0,
                position.Position.X - (FlyleafHost.ActualSize.X - videoRatio * FlyleafHost.ActualSize.Y) / 2);

            videoPositionX = Math.Min(Player.Video.Width,
                renderPositionX * Player.Video.Height / FlyleafHost.ActualSize.Y);
            videoPositionY = Math.Min(Player.Video.Height,
                renderPositionY * Player.Video.Height / FlyleafHost.ActualSize.Y);
        }
        else // Letter-boxed
        {
            renderPositionX = Math.Max(0, position.Position.X);
            renderPositionY = Math.Max(0,
                position.Position.Y - (FlyleafHost.ActualSize.Y - FlyleafHost.ActualSize.X / videoRatio) / 2);

            videoPositionX = Math.Min(Player.Video.Width,
                renderPositionX * Player.Video.Width / FlyleafHost.ActualSize.X);
            videoPositionY = Math.Min(Player.Video.Height,
                renderPositionY * Player.Video.Width / FlyleafHost.ActualSize.X);
        }

        _selectionRectangle = new SelectionRectangle(new Point(videoPositionX, videoPositionY),
            new Point(videoPositionX, videoPositionY));
        RenderSelectionRectangle();
    }

    private void Canvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!e.Pointer.IsInContact || CropButton.IsChecked != true)
        {
            return;
        }

        var position = e.GetCurrentPoint(sender as UIElement);
        double videoPositionX;
        double videoPositionY;
        double renderPositionX;
        double renderPositionY;

        var hostRatio = FlyleafHost.ActualSize.X / FlyleafHost.ActualSize.Y;
        var videoRatio = Player.Video.AspectRatio.Value;
        if (hostRatio > videoRatio) // Pillar-boxed
        {
            renderPositionY = Math.Max(0, position.Position.Y);
            renderPositionX = Math.Max(0,
                position.Position.X - (FlyleafHost.ActualSize.X - videoRatio * FlyleafHost.ActualSize.Y) / 2);

            videoPositionX = Math.Min(Player.Video.Width,
                renderPositionX * Player.Video.Height / FlyleafHost.ActualSize.Y);
            videoPositionY = Math.Min(Player.Video.Height,
                renderPositionY * Player.Video.Height / FlyleafHost.ActualSize.Y);
        }
        else // Letter-boxed
        {
            renderPositionX = Math.Max(0, position.Position.X);
            renderPositionY = Math.Max(0,
                position.Position.Y - (FlyleafHost.ActualSize.Y - FlyleafHost.ActualSize.X / videoRatio) / 2);

            videoPositionX = Math.Min(Player.Video.Width,
                renderPositionX * Player.Video.Width / FlyleafHost.ActualSize.X);
            videoPositionY = Math.Min(Player.Video.Height,
                renderPositionY * Player.Video.Width / FlyleafHost.ActualSize.X);
        }

        if (_selectionRectangle != null)
        {
            _selectionRectangle.EndPoint = new Point(videoPositionX, videoPositionY);
        }

        RenderSelectionRectangle();
    }

    private void FlyleafHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        RenderSelectionRectangle();
    }

    private void CropButton_Click(object sender, RoutedEventArgs e)
    {
        SelectionRectangle.Visibility = CropButton.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SelectionRectangle_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        _advancedSaveWindow?.InvalidatePreview();
        RenderSelectionRectangle();
    }

    private void RenderSelectionRectangle()
    {
        if (_selectionRectangle == null)
        {
            return;
        }

        var hostRatio = FlyleafHost.ActualSize.X / FlyleafHost.ActualSize.Y;
        var videoRatio = Player.Video.AspectRatio.Value;
        double renderPositionX;
        double renderPositionY;
        if (hostRatio > videoRatio) // Pillar-boxed
        {
            renderPositionX = _selectionRectangle.TopLeft.X * FlyleafHost.ActualSize.Y / Player.Video.Height +
                              (FlyleafHost.ActualSize.X - videoRatio * FlyleafHost.ActualSize.Y) / 2;
            renderPositionY = _selectionRectangle.TopLeft.Y * FlyleafHost.ActualSize.Y / Player.Video.Height;

            Canvas.SetTop(SelectionRectangle, renderPositionY);
            Canvas.SetLeft(SelectionRectangle, renderPositionX);
            SelectionRectangle.Width = _selectionRectangle.Width * FlyleafHost.ActualSize.Y / Player.Video.Height;
            SelectionRectangle.Height = _selectionRectangle.Height * FlyleafHost.ActualSize.Y / Player.Video.Height;
        }
        else
        {
            renderPositionX = _selectionRectangle.TopLeft.X * FlyleafHost.ActualSize.X / Player.Video.Width;
            renderPositionY = _selectionRectangle.TopLeft.Y * FlyleafHost.ActualSize.X / Player.Video.Width +
                              (FlyleafHost.ActualSize.Y - FlyleafHost.ActualSize.X / videoRatio) / 2;

            Canvas.SetTop(SelectionRectangle, renderPositionY);
            Canvas.SetLeft(SelectionRectangle, renderPositionX);
            SelectionRectangle.Width = _selectionRectangle.Width * FlyleafHost.ActualSize.X / Player.Video.Width;
            SelectionRectangle.Height = _selectionRectangle.Height * FlyleafHost.ActualSize.X / Player.Video.Width;
        }
    }

    private void DefaultTitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        if (FilesColumn.Width.Value > 0)
        {
            savedWidth = FilesColumn.Width.Value;
            FilesColumn.Width = new GridLength(0);
            RootGrid.ColumnDefinitions[1].Width = new GridLength(0);
        } else
        {
            FilesColumn.Width = new GridLength(savedWidth);
            RootGrid.ColumnDefinitions[1].Width = GridLength.Auto;
        }
    }
}
