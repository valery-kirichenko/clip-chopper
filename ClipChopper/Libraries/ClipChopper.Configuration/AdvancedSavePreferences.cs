using System.Collections.Generic;
using ClipChopper.Domain;

namespace ClipChopper.Configuration
{
    public sealed class AdvancedSavePreferences
    {
        private readonly SettingsFile _file;
        private bool _unsavedShare;
        private bool _unsavedDestination;

        public AdvancedSavePreferences(AppSettings app, SettingsFile file)
        {
            _file = file;
            Settings = new AdvancedSaveSettings
            {
                OutputExtension = app.UserSettings.OutputExtension,
                OutputFolder = app.UserSettings.OutputFolder,
                Video = app.VideoSettings,
                Presets = app.VideoPresets,
                Audio = new AudioSelection(app.AudioSettings.Mode, []),
                Share = app.ShareSettings,
            };
        }

        public AdvancedSaveSettings Settings { get; private set; }
        public bool HasUnsavedVideo { get; private set; }
        public bool HasUnsavedAudio { get; private set; }
        public bool HasUnsavedOutput => _unsavedShare || _unsavedDestination;

        public void SetEncoder(string encoder)
        {
            SetVideo(Settings.Video.WithEncoder(encoder, Settings.Presets));
        }

        public void SetVideo(VideoSettings video)
        {
            if (video != Settings.Video || HasUnsavedVideo)
            {
                Settings = Settings with { Video = video };
                HasUnsavedVideo = !_file.TrySaveVideo(video);
            }
        }

        public void SetAudioMode(AudioMode mode)
        {
            Settings = Settings with { Audio = Settings.Audio with { Mode = mode } };
            HasUnsavedAudio = !_file.TrySaveAudio(mode);
        }

        public void SelectTracks(IReadOnlyList<int> streamIndices)
        {
            // Track indices belong to one recording. Only the audio mode survives a restart.
            Settings = Settings with { Audio = Settings.Audio with { StreamIndices = streamIndices } };
        }

        public void SetShare(ShareSettings share)
        {
            if (share != Settings.Share || _unsavedShare)
            {
                Settings = Settings with { Share = share };
                _unsavedShare = !_file.TrySaveShare(share);
            }
        }

        public void SetOutputExtension(VideoExtension? extension)
        {
            if (extension != Settings.OutputExtension)
            {
                Settings = Settings with { OutputExtension = extension };
                SaveOutput();
            }
        }

        public void SetOutputFolder(string? folder)
        {
            Settings = Settings with { OutputFolder = folder };
            SaveOutput();
        }

        private void SaveOutput()
        {
            _unsavedDestination = !_file.TrySaveOutput(Settings.OutputExtension, Settings.OutputFolder);
        }
    }
}
