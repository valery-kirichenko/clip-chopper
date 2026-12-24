# Settings

[SettingsFile](SettingsFile.cs) loads the [embedded defaults](settings.json) and then the optional file at `%LOCALAPPDATA%\ClipChopper\settings.json`. Startup and **Retry** both run the binder and validators.

| Section | Keys and behavior |
| --- | --- |
| [NamingSettings](../ClipChopper.Domain/Output/NamingSettings.cs) | `TrimTemplate` and `ShareTemplate` omit the extension. `Suffix` accepts `Parentheses` or `Underscore`. See [file names and preview](../../../Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#file-names-and-preview). |
| [FFmpegSettings](FFmpegSettings.cs) | `ExistingFolder` stores the absolute path you choose. `UserFolder` and `MachineFolder` are relative to Local App Data and Program Files. `DownloadUrl` opens the manual download page. |
| [UserSettings.Files](FilesSettings.cs) | `PreviousPath` is an absolute folder. `SortAttribute` and `SortKind` select the order. |
| [UserSettings.Editor](EditorSettings.cs) | `FilesPaneWidth` and `StartupVolume` apply on the next launch. `PreciseSeeking` selects Auto or Always for playback. |
| [UserSettings.Appearance](AppearanceSettings.cs) | `Theme` defaults to `System` and also accepts `Light` or `Dark`. `UseMicaAlt` changes the backdrop independently and defaults to false. |
| [UserSettings.Updates](UpdateSettings.cs) | `Channel` defaults to `Stable`. Set it to `PreRelease` to include previews. `CheckDaily` defaults to off. |
| [UserSettings.Saving](SavingSettings.cs) | `OutputExtension` and `OutputFolder` default to the source type and folder. `ShareExtension` sets the main file type. `SaveHistoryEnabled` turns on [save history](../../../Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#save-history). |
| [WindowSettings](WindowSettings.cs) | The editor saves its normal position and size in pixels, the display DPI and the maximized state on close. It fits the window to the current work area and never starts minimized. |
| [VideoSettings](../ClipChopper.Domain/VideoSettings.cs) | Missing keys inherit the embedded profile. By default, `Reencode` is false and Save writes one trim. A null height, frame rate or bitrate uses the source value. An invalid profile falls back to the embedded profile and keeps valid family presets. |
| [VideoPresets](../ClipChopper.Domain/VideoPresets.cs) | `Cpu` and `Nvenc` supply the preset for each encoder family. Advanced Save uses them for a missing preset or a switch between families. |
| [AudioSettings](AudioSettings.cs) | `Mode` selects `Copy`, `Mix` or `Selected`. `ApplyWhenCopyingVideo` enables an explicit audio edit without video encoding. Quick Save stores no track numbers. |
| [ShareSettings](../ClipChopper.Domain/ShareSettings.cs) | `SeparateFile` requests an extra trim with all source audio tracks. Both outputs use the original marks. |

Advanced Save starts with all tracks checked. Switching modes keeps the selection for the current recording.
**Save as default** keeps the mode without track numbers. Quick Save uses all tracks for `Mix` and no tracks for `Selected`.
With the track list visible, clear all tracks for a silent share copy.
The extra trim keeps all audio tracks.
For HEVC encoding in MP4 and MOV, the app uses the `hvc1` tag.

The Video page shows the [FFmpeg arguments][options] for the main file.
Use Output to choose the [files to save][advanced].
The [target size][target] applies to one export. The app stores no size
limit in the profile.

[options]: ../ClipChopper.Compression/Arguments/VideoArguments.cs
[advanced]: ../../../Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#advanced-save
[target]: ../../../Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#target-size

## Validation and writes

- [FFmpeg rules](Validation/FFmpegSettingsValidator.cs) run through DataAnnotations. [Startup](../ClipChopper.FFmpegSetup/FFmpegStartup.cs) reads settings again on **Retry**. Administrator launches use the embedded FFmpeg values and skip the user folder. [DLL compatibility](../ClipChopper.FFmpegSetup/FFmpegBinaries.cs) depends on the player bindings.
- [User rules](Validation/UserSettingsValidator.cs) validate each group under [UserSettings](UserSettings.cs). An invalid value does not reset its neighbors. Writes use a temporary file and preserve other values.
- If the window bounds are invalid, the editor uses the default size.

## Change a setting

The [downloader](../ClipChopper.FFmpegSetup/FFmpegRelease.cs) uses the latest stable release by default. To request a specific tag, set `FFmpegSettings.DownloadVersion` to its numeric version string. Remove the key to follow the latest release again. `TestedVersion` only changes the label. These settings leave existing installations in place.

For a local override, close the app and edit the relevant section. For example, `{"UserSettings":{"Files":{"SortKind":"Descending"}}}` reverses the order. Restart the app.

For a new key, update the section type, its validator and the [tests](../../Tests/ClipChopper.WinUIApp.UiTests/Tests/Settings/SettingsValidationTests.cs). Keep fixed identifiers in [AppConstants](AppConstants.cs) and shared paths in [SettingsPaths](SettingsPaths.cs).
The [build properties](../../Directory.Build.props) pin the development download. Changing the tested version label leaves that download unchanged.
