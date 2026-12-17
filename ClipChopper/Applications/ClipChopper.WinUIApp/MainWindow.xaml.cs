using ClipChopper.Domain;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.Automation;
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
using MediaInfo.Analysis;
using System.Collections.ObjectModel;
using System.Drawing;
using FFMpegCore;
using Windows.ApplicationModel.DataTransfer;
using System.IO;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using System.Threading.Tasks;
using System.Threading;
using CommunityToolkit.WinUI.Controls;
using FFMpegCore.Exceptions;
using Point = Windows.Foundation.Point;
using Size = Windows.Foundation.Size;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace ClipChopper.WinUIApp
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        private readonly AdvancedSaveSettings _saveSettings;
        private readonly EncoderCheck _encoders;
        private readonly SemaphoreSlim _dialogGate = new(1, 1);
        private readonly SettingsFile _settingsFile;
        private AdvancedSaveWindow? _advancedSaveWindow;

        private static bool IsAllowedExtension(string extension)
        {
            return EditorDefaults.FileTypes.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        public Player Player { get; set; }
        UISettings settings = new();
        SymbolIcon iconPlay = new SymbolIcon(Symbol.Play);
        SymbolIcon iconPause = new SymbolIcon(Symbol.Pause);
        private readonly ClipOpenState _clip = new();
        private SelectionRectangle? _selectionRectangle;
        public ObservableCollection<AudioTrack> AudioTracks { get; } = new();
        private FileInfo? SelectedFile => _clip.Source;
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
                    _settingsFile.TrySave(nameof(UserSettings.PreviousPath), _selectedFolder.FullName);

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
                _settingsFile.TrySave(nameof(UserSettings.SortAttribute), value.ToString());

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
                _settingsFile.TrySave(nameof(UserSettings.SortKind), value.ToString());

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

        private bool preciseSeekingShortcutEnabled = false;
        private bool preciseSeekingShortVideoEnabled = false;

        private readonly LaunchOptions _launchOptions;

        internal MainWindow(LaunchOptions launchOptions, SettingsFile settingsFile, AppSettings appSettings, string ffmpegFolder)
        {
            var user = appSettings.UserSettings;
            _launchOptions = launchOptions;
            _settingsFile = settingsFile;
            _saveSettings = new AdvancedSaveSettings
            {
                OutputExtension = user.OutputExtension,
                OutputFolder = user.OutputFolder,
                Video = appSettings.VideoSettings,
                Share = appSettings.ShareSettings,
                Presets = appSettings.VideoPresets,
                Audio = new AudioSelection(appSettings.AudioSettings.Mode, []),
            };
            _sortAttribute = user.SortBy;
            _sortKind = user.Order;

            Config config = new Config();
            Color color = ((SolidColorBrush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"]).Color;
            config.Video.BackColor = (System.Windows.Media.Color)ColorConverter.ConvertFromString(color.ToHex());
            config.Playback.AutoPlay = false;
            config.Video.AllowProfileMismatch = true;
            Player = new Player(config);
            Player.Audio.Volume = _launchOptions.UiTest ? 0 : EditorDefaults.InitialVolume;
            Player.PropertyChanged += Player_PropertyChanged;
            Player.OpenCompleted += Player_OpenCompleted;


            this.InitializeComponent();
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
            _encoders = new EncoderCheck(ffmpegFolder);
            Closed += (_, _) =>
            {
                _encoders.Dispose();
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

            if (Directory.Exists(user.PreviousPath))
            {
                _selectedFolder = new DirectoryInfo(user.PreviousPath);
                RefreshFolder();
            }
        }

        private void AudioTracks_CollectionChanged(object? sender,
            System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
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
            if (!e.Success || e.IsSubtitles)
            {
                return;
            }

            var version = _clip.Version;
            DispatcherQueue.TryEnqueue(async () =>
            {
                if (version != _clip.Version || !Player.CanPlay || SelectedFile is not { } source ||
                    !source.FullName.Equals(e.Url, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                InitializeClip();
                if (Player.Audio.Streams.Count > 0)
                {
                    await _clip.LoadAudioTracksAsync(ReadAudioTracksAsync(source.FullName), ShowAudioTracks);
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

            switch (Player.Duration / TimeSpan.TicksPerSecond)
            {
                case < EditorDefaults.ShortClipSeconds when !Player.Config.Playback.SeekAccurate:
                    preciseSeekingShortVideoEnabled = true;
                    Player.Config.Playback.SeekAccurate = true;
                    break;
                case > EditorDefaults.ShortClipSeconds when preciseSeekingShortVideoEnabled:
                    preciseSeekingShortVideoEnabled = false;
                    Player.Config.Playback.SeekAccurate = false;
                    break;
            }
        }

        private static async Task<AudioTrackMetadata[]> ReadAudioTracksAsync(string path)
        {
            var media = await MediaInfoAnalyzer.CreateDefault().AnalyzeAsync(path);
            return media.Success
                ? media.AudioStreams.Select(track => new AudioTrackMetadata(track.Name, track.Tags?.Title, track.Language)).ToArray()
                : Array.Empty<AudioTrackMetadata>();
        }

        private void ShowAudioTracks(AudioTrackMetadata[] tracks)
        {
            var streamIndex = -1;
            var trackNumber = 0;
            foreach (var stream in Player.Audio.Streams)
            {
                streamIndex++;
                if (stream.CodecID == Flyleaf.FFmpeg.AVCodecID.None) { continue; }
                var name = AudioTrackLabel.Get(tracks, streamIndex, ++trackNumber);
                AudioTracks.Add(new(streamIndex, stream.StreamIndex, name));
            }

            AudioTrackSelector.SelectedIndex = 0;
        }

        private void Fragment_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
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
                if (_clip.Range != fragment)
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
                if (_launchOptions.ExposeRange)
                {
                    var startMs = (int)(fragment.Start / TimeSpan.TicksPerMillisecond);
                    var stopMs = (int)(fragment.Stop / TimeSpan.TicksPerMillisecond);
                    AutomationProperties.SetItemStatus(SeekSlider, RangeStatusFormat.Format(startMs, stopMs));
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
            AutomationProperties.SetItemStatus(VolumeSlider, MuteStatusFormat.Format(Player.Audio.Mute || Player.Audio.Volume == 0));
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
            var placement = normalBounds;
            if (saved?.Maximized == true)
            {
                placement = placement with { Maximized = true };
                presenter.Maximize();
            }

            window.Changed += (_, _) => RememberPlacement();
            window.Closing += (_, _) =>
            {
                RememberPlacement();
                _settingsFile.TrySaveWindow(placement);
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
                    placement = normalBounds;
                }
                else if (presenter.State == OverlappedPresenterState.Maximized)
                {
                    // A smaller display must not shrink the original bounds on the return trip.
                    var area = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest).WorkArea;
                    int currentDpi = GetDpiForWindow(handle);
                    var bounds = EditorWindowBounds.Fit(normalBounds, area, currentDpi);
                    placement = new WindowSettings(bounds.X, bounds.Y, bounds.Width, bounds.Height, currentDpi, true);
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

            var newFile = e.AddedItems[0] as FileInfo;
            if (newFile == null)
            {
                return;
            }

            newFile.Refresh();
            if (!newFile.Exists)
            {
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

            SelectFile(newFile);
            Player.OpenAsync(newFile.FullName);
        }

        private void SelectFile(FileInfo? source)
        {
            _clip.Select(source);
            _selectionRectangle = null;
            SelectionRectangle.Width = 0;
            SelectionRectangle.Height = 0;
            FragmentRange.Width = 0;
            if (_launchOptions.ExposeRange)
            {
                AutomationProperties.SetItemStatus(SeekSlider, string.Empty);
            }
            AudioTracks.Clear();
            _saveSettings.Audio = _saveSettings.Audio with { StreamIndices = [] };
        }

        /// <summary>
        /// Opens a file from the launch options and shows its folder in the list.
        /// It does not save the folder as PreviousPath.
        /// </summary>
        public void OpenFile(string path)
        {
            if (!IsAllowedExtension(Path.GetExtension(path)))
            {
                return;
            }

            var source = new FileInfo(path);
            SelectFile(source);
            _selectedFolder = source.Directory;
            RefreshFolder();
            Player.OpenAsync(source.FullName);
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

        private string? RequiredEncoder => CropButton.IsChecked == true
            ? EditorDefaults.CropEncoder
            : _saveSettings.Video.Reencode ? _saveSettings.Video.Encoder : null;

        private async Task<bool> CanEncodeAsync()
        {
            if (RequiredEncoder is not { } encoder)
            {
                return true;
            }

            var available = await _encoders.Current;
            if (RequiredEncoder != encoder || Content.XamlRoot == null)
            {
                return false;
            }

            if (available.Contains(encoder))
            {
                return true;
            }

            await ShowEncoderErrorAsync(encoder, trimmed: false);
            return false;
        }

        private async Task ShowDialogAsync(ContentDialog dialog)
        {
            // A file can disappear while a save runs. WinUI allows one dialog per window.
            await _dialogGate.WaitAsync();
            try
            {
                if (Content.XamlRoot is { } root)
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

        private Task ShowEncoderErrorAsync(string encoder, bool trimmed)
        {
            var message = new TextBlock
            {
                Text = $"The encoder {encoder} is unavailable. " + (!trimmed && CropButton.IsChecked == true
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

        private bool ShareOnly => _saveSettings.Video.Reencode && !_saveSettings.Share.SeparateFile && CropButton.IsChecked != true;

        private async Task<string?> PickSavePathAsync(FileInfo source, bool shareOnly)
        {
            var savePicker = new FileSavePicker(AppWindow.Id);
            savePicker.SuggestedStartLocation = PickerLocationId.VideosLibrary;
            var sourceExtension = source.Extension.ToLowerInvariant();
            var initialExtension = shareOnly ? ".mp4" : _saveSettings.OutputExtension ?? sourceExtension;
            var suggestedName = initialExtension == sourceExtension ? source.Name : Path.ChangeExtension(source.Name, initialExtension);
            savePicker.SuggestedFileName = shareOnly ? Path.ChangeExtension(source.Name, ".share.mp4") : "Chopped " + suggestedName;
            if (shareOnly)
            {
                savePicker.FileTypeChoices.Add("MP4 video", new List<string> { ".mp4" });
            }
            else
            {
                foreach (var extension in EditorDefaults.FileTypes.OrderByDescending(extension => extension == initialExtension))
                {
                    var label = extension == sourceExtension ? "Keep as is" : $"{extension[1..].ToUpperInvariant()} video";
                    savePicker.FileTypeChoices.Add(label, new List<string> { extension });
                }
            }

            var file = await savePicker.PickSaveFileAsync();
            return file?.Path;
        }

        private async void SaveButton_Click(object sender, RoutedEventArgs e) => await SaveAsync(saveAs: false);

        private async void SaveAs_Click(object sender, RoutedEventArgs e) => await SaveAsync(saveAs: true);

        private async Task SaveAsync(bool saveAs)
        {
            if (!SaveAction.IsEnabled || SelectedFile is not { } source || _clip.Range is not { } fragment)
            {
                return;
            }

            var trimmed = false;
            var shareOnly = ShareOnly;
            SaveAction.IsEnabled = false;
            SaveAsMenuItem.IsEnabled = false;
            try
            {
                if (!await CanEncodeAsync() || SelectedFile != source || _clip.Range != fragment || shareOnly != ShareOnly)
                {
                    return;
                }

                string path;
                if (saveAs)
                {
                    var picked = await PickSavePathAsync(source, shareOnly);
                    if (picked == null || !await CanEncodeAsync() || SelectedFile != source || _clip.Range != fragment || shareOnly != ShareOnly)
                    {
                        return;
                    }

                    path = picked;
                }
                else
                {
                    var folder = _saveSettings.OutputFolder ?? source.DirectoryName
                        ?? throw new InvalidOperationException("Choose an output folder in Advanced Save.");
                    var name = shareOnly
                        ? Path.ChangeExtension(source.Name, ".share.mp4")
                        : "Trimmed " + Path.ChangeExtension(source.Name, _saveSettings.OutputExtension ?? source.Extension);
                    path = Path.Combine(folder, name);
                }

                var start = TimeSpan.FromTicks(fragment.Start);
                var stop = TimeSpan.FromTicks(fragment.Stop);
                var profile = _saveSettings.Video;
                var share = profile.Reencode && CropButton.IsChecked != true;
                var fromTrim = share && !shareOnly && _saveSettings.Share.UseTrimmedFile;
                var audio = fromTrim ? AudioForTrim(_saveSettings.Audio) : _saveSettings.Audio;
                if (shareOnly && !string.Equals(Path.GetExtension(path), ".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Choose an MP4 file for the compressed video.");
                }
                if (string.Equals(source.FullName, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Choose a different file from the source recording.");
                }

                if (stop <= start)
                {
                    throw new InvalidOperationException("The end mark must be after the start mark.");
                }

                var range = new EncodingRange(start, stop);
                using var output = new PendingOutput(path, Path.GetExtension(path));
                if (shareOnly)
                {
                    SaveButtonText.Text = "Encoding...";
                    await ShareEncoder.EncodeAsync(source.FullName, output.TemporaryPath, profile, audio, ShowEncodingProgress, range);
                }
                else
                {
                    await TrimAsync(source.FullName, output.TemporaryPath, start, stop);
                }

                if (saveAs)
                {
                    output.PublishPicked();
                }
                else
                {
                    path = output.PublishQuick();
                }

                if (shareOnly)
                {
                    return;
                }

                trimmed = true;
                if (share)
                {
                    // A re-check can finish while FFmpeg writes the trim.
                    if (!(await _encoders.Current).Contains(profile.Encoder))
                    {
                        await ShowEncoderErrorAsync(profile.Encoder, trimmed: true);
                        return;
                    }

                    SaveButtonText.Text = "Encoding...";
                    using var copy = new PendingOutput(path, ".mp4");
                    await ShareEncoder.EncodeAsync(
                        fromTrim ? path : source.FullName,
                        copy.TemporaryPath,
                        profile,
                        audio,
                        ShowEncodingProgress,
                        fromTrim ? null : range
                    );
                    copy.PublishShare();
                }
            }
            catch (Exception exception)
            {
                var dialog = new EncodingErrorContentDialog
                {
                    ViewModel =
                    {
                        ErrorText = trimmed ? "The trim is safe. The share copy failed."
                            : shareOnly ? "Could not save the compressed video." : "Could not save the trim.",
                        Log = exception is FFMpegProcessException processError
                            ? $"FFmpeg exit code {processError.Result.ExitCode}.{Environment.NewLine}" +
                                string.Join(Environment.NewLine, processError.Result.StandardError)
                            : exception.Message,
                    },
                };
                await ShowDialogAsync(dialog);
            }
            finally
            {
                SaveButtonText.Text = "Save";
                SaveAction.IsEnabled = true;
                SaveAsMenuItem.IsEnabled = true;
            }
        }

        private AudioSelection AudioForTrim(AudioSelection audio)
        {
            if (audio.Mode != AudioMode.Selected)
            {
                return audio;
            }

            // TrimAsync maps all video streams first, then the audio streams in player order.
            var offset = Player.Video.Streams.Count;
            var indices = Player.Audio.Streams.Select(stream => stream.StreamIndex).ToArray();
            return audio with { StreamIndices = audio.StreamIndices.Select(id => offset + Array.IndexOf(indices, id)).ToArray() };
        }

        private void ShowEncodingProgress(double progress) => ShowSaveProgress("Encoding", progress);

        private void ShowSaveProgress(string stage, double progress)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!SaveAction.IsEnabled)
                {
                    SaveButtonText.Text = $"{stage} {Math.Round(progress)}%";
                }
            });
        }

        private Task TrimAsync(string source, string destination, TimeSpan start, TimeSpan stop)
        {
            // MP4 rebuilds timecode from video metadata. Mapping the MOV tmcd track directly fails.
            var extension = Path.GetExtension(destination).ToLowerInvariant();
            var data = Player.MainDemuxer.DataStreams.Where(stream =>
                extension == ".mov" || (extension == ".mp4" && stream.CodecID == Flyleaf.FFmpeg.AVCodecID.BinData)
            );
            var streams = Player.Video.Streams.Select(stream => stream.StreamIndex)
                .Concat(Player.Audio.Streams.Select(stream => stream.StreamIndex))
                .Concat(Player.Subtitles.Streams.Select(stream => stream.StreamIndex))
                .Concat(data.Select(stream => stream.StreamIndex));
            return ClipTrimmer.TrimAsync(
                source,
                destination,
                start,
                stop,
                streams,
                progress => ShowSaveProgress("Trimming", progress),
                CropButton.IsChecked == true && _selectionRectangle is { } area ? options => ConfigureCrop(options, area) : null
            );
        }

        private void ConfigureCrop(FFMpegOutputOptions options, SelectionRectangle area)
        {
            options
                .WithVideoCodec(EditorDefaults.CropEncoder)
                .WithCustomArgument($"-preset {EditorDefaults.CropPreset}")
                .WithVideoBitrate(EditorDefaults.CropBitrateKbps)
                .WithVideoFilters(filterOptions =>
                {
                    filterOptions.WithFilter(
                        new CropArgument(
                            (int)Math.Round(area.Width),
                            (int)Math.Round(area.Height),
                            (int)Math.Round(area.TopLeft.X),
                            (int)Math.Round(area.TopLeft.Y)
                        )
                    );
                    if (Player.VideoDemuxer.VideoStream.ColorSpace == ColorSpace.BT2020)
                    {
                        filterOptions.WithFilter(new FormatArgument());
                        filterOptions.WithFilter(new HwUploadArgument());
                        filterOptions.WithFilter(new ToneMapOpenCLArgument(tonemap: "hable", desat: 0, range: "pc", format: EditorDefaults.ToneMapFormat));
                        filterOptions.WithFilter(new HwDownloadArgument());
                        filterOptions.WithFilter(new FormatArgument(EditorDefaults.ToneMapFormat));
                    }
                });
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

            DirectoryList.ItemsSource = SelectedFolder.EnumerateFiles()
                .Where(file => IsAllowedExtension(file.Extension))
                .OrderBy(file => file, Comparer<FileInfo>.Create((x, y) =>
                {
                    var comparisonResult = SortAttribute switch
                    {
                        SortAttributeEnum.Name => String.Compare(x.Name, y.Name, StringComparison.Ordinal),
                        SortAttributeEnum.Date => x.LastWriteTime.CompareTo(y.LastWriteTime),
                        SortAttributeEnum.Size => x.Length.CompareTo(y.Length),
                        _ => throw new ArgumentOutOfRangeException(nameof(SortAttribute)),
                    };
                    if (SortKind == SortKindEnum.Descending)
                    {
                        comparisonResult *= -1;
                    }

                    return comparisonResult;
                }));
            SelectedFile?.Refresh();
            if (SelectedFile != null && !SelectedFile.Exists)
            {
                SelectFile(null);
            }

            if (SelectedFile != null && (SelectedFile.Directory?.FullName.Equals(SelectedFolder.FullName) ?? false))
            {
                DirectoryList.SelectedIndex = DirectoryList.Items
                    .TakeWhile(x => !SelectedFile.FullName.Equals(((FileInfo)x).FullName)).Count();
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
                case StorageFile file:
                    if (!IsAllowedExtension(file.FileType))
                    {
                        return;
                    }

                    var source = new FileInfo(file.Path);
                    var folderPath = (await file.GetParentAsync()).Path;
                    SelectFile(source);
                    SelectedFolder = new DirectoryInfo(folderPath);
                    Player.OpenAsync(source.FullName);
                    break;
                case StorageFolder folder:
                    SelectedFolder = new DirectoryInfo(folder.Path);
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
                _advancedSaveWindow = new AdvancedSaveWindow(_saveSettings, EditorDefaults.FileTypes, AudioTracks, _settingsFile, _encoders);
                _advancedSaveWindow.ShowCrop(CropButton.IsChecked == true);
                _advancedSaveWindow.Closed += (_, _) => _advancedSaveWindow = null;
            }

            SecondaryWindowPlacement.PlaceOnDisplay(
                _advancedSaveWindow.AppWindow,
                DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest),
                RootGrid.XamlRoot.RasterizationScale,
                EditorDefaults.AdvancedSaveWidth,
                EditorDefaults.AdvancedSaveHeight
            );

            if (_launchOptions.UiTest)
            {
                NoActivateWindow.Show(_advancedSaveWindow);
            }
            else
            {
                _advancedSaveWindow.Activate();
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
            var fileInfo = (FileInfo)e.Items.First();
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
                var draggedFile = (FileInfo)e.Items.First();
                draggedFile.Refresh();
                if (!draggedFile.Exists)
                {
                    RefreshFolder();
                }
            }
        }

        private void Grid_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Shift && !Player.Config.Playback.SeekAccurate)
            {
                Player.Config.Playback.SeekAccurate = true;
                preciseSeekingShortcutEnabled = true;
            }
        }

        private void Grid_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Shift && preciseSeekingShortcutEnabled)
            {
                Player.Config.Playback.SeekAccurate = false;
                preciseSeekingShortcutEnabled = false;
            }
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
            if (RootGrid.ColumnDefinitions[0].Width.Value > 0)
            {
                savedWidth = RootGrid.ColumnDefinitions[0].Width.Value;
                RootGrid.ColumnDefinitions[0].Width = new GridLength(0);
                RootGrid.ColumnDefinitions[1].Width = new GridLength(0);
            } else
            {
                RootGrid.ColumnDefinitions[0].Width = new GridLength(savedWidth);
                RootGrid.ColumnDefinitions[1].Width = GridLength.Auto;
            }
        }
    }
}
