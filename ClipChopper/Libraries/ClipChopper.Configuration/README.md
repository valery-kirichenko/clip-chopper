# Settings

[SettingsFile](SettingsFile.cs) loads the [embedded defaults](settings.json) and then the optional file at `%LOCALAPPDATA%\ClipChopper\settings.json`. Startup and **Retry** both run the binder and validators.

| Section | Keys and behavior |
| --- | --- |
| [FFmpegSettings](FFmpegSettings.cs) | `UserFolder` and `MachineFolder` are relative to Local App Data and Program Files. `DownloadUrl` is an HTTPS link. `TestedVersion` is a version label. |
| [UserSettings](UserSettings.cs) | `PreviousPath` is an absolute folder. `SortAttribute` and `SortKind` select the order. `OutputExtension` sets the initial file type. A null value keeps the source type. |

## Validation and writes

- [FFmpeg rules](FFmpegSettingsValidator.cs) run through DataAnnotations. Invalid setup opens **Retry**. Administrator launches use the embedded FFmpeg values and skip the user folder. [DLL compatibility](../../Applications/ClipChopper.WinUIApp/FFmpegBinaries.cs) depends on the player bindings.
- [User rules](UserSettingsValidator.cs) discard invalid choices individually. A write updates one key through a temporary file and preserves other values.

## Change a setting

For a local override, close the app and edit the relevant section. For example, `{"UserSettings":{"SortKind":"Descending"}}` reverses the order. Restart the app.

For a new key, update the section type, its validator and the [tests](../../Tests/ClipChopper.WinUIApp.UiTests/Tests/SettingsValidationTests.cs). Keep fixed identifiers in [AppConstants](AppConstants.cs) and shared paths in [SettingsPaths](SettingsPaths.cs).
The [build properties](../../Directory.Build.props) pin the development download. Changing the tested version label leaves that download unchanged.
