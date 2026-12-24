# Clip Chopper startup

Use a [normal launch](#current-behavior) to reproduce an editor problem.
An isolated test can hide a faulty encoder because it skips hardware
probes. [Interactive diagnostics](#proposal-for-interactive-diagnostics)
remain a proposal.

[FFmpeg and recovery](#ffmpeg-and-recovery) ·
[Evidence and privacy](#evidence-and-privacy)

## Current behavior

[App][app] reads the [arguments][parser] once. [StartupSession][session]
chooses the paths before logging starts. The editor and setup window
use the same session through every retry.

| Behavior | Normal launch | Isolated launch with `--ui-test` |
| --- | --- | --- |
| Storage | Local app data | Test folder or no settings directory |
| Windows | Activate | Show without activation |
| Audio | Saved volume | Zero volume and a disconnected slider |
| Encoder probes | All supported candidates | Software candidates only |
| App updates | Manual and optional daily requests | Manual, local only |

The [driver][driver] chooses the desktop. A test exposes mute status
even on a visible desktop.
[SettingsPaths](../ClipChopper/Libraries/ClipChopper.Configuration/SettingsPaths.cs)
ignores test variables on normal launches and in tests with administrator
rights. Otherwise,
`CLIPCHOPPER_UITEST_FFMPEG_ROOT` takes priority over
`CLIPCHOPPER_UITEST_SETTINGS_ROOT`. Only the former also confines FFmpeg
lookup to the test folder. A missing test folder never selects personal
settings.

Normal update requests go to GitHub with redirects off. The test driver
starts the same executable, so the app must handle manual requests
locally. Its HTTP handler reads `test-release.json` from the test folder.
If the file is missing, the request fails without network access.

Option names are case-sensitive. Unknown options and invalid values
leave earlier choices intact. The last valid `--theme Light` or
`--theme Dark` wins over the saved theme for this process, even after
a settings change. Theme values ignore case. After startup, the editor
tries the last valid `--open` path. If the file is missing, the editor
stays open and records a failure. Independently, `--expose-range` publishes
the marks in milliseconds through [UI Automation][controls].

## FFmpeg and recovery

[FFmpeg startup][startup] loads the embedded defaults and the user file.
The [search order][lookup] starts with a marked developer build, then
the selected or saved folder, the user installation and the machine
installation. Elevation excludes user choices and the user installation.

If setup needs a repair, follow the [setup instructions][setup].
Retry reloads settings and searches again. A native load failure can
leave libraries in memory, so repair the files and restart the process.
The editor, encoder probes and app update session start only after the
engine loads. The FFmpeg download uses a separate client. Isolating app
updates does not block that download.

## Proposal for interactive diagnostics

No new option or setting exists yet. If a failure warrants a workaround,
start with one reversible experiment. For example, skip hardware probes for
one launch. Keep focus, personal settings, sound, playback and update
consent unchanged. Show the restriction and explain how to restart
normally. Keep the saved encoder. If a save needs it, explain why it is
unavailable and let the user choose a software encoder explicitly.

[Firefox Troubleshoot Mode][firefox] illustrates recovery by restart.
[VS Code][code] offers separate controls for GPU acceleration and verbose
output. A narrow choice lets support vary one condition at a time.

1. Exercise [launch behavior][tests], setup retries, theme changes,
   manual offline requests and clean exit with the current options.
2. After review, add a typed, disable-only choice to `LaunchOptions`.
   Apply it in the interactive session before the first probe. Test
   malformed input, repeated options, a normal restart and a setup retry.
   Ignore diagnostic choices in test sessions. No option can change
   trusted paths, grant network consent or select a release server.
3. Only if users need a lasting workaround, add a validated field under
   `UserSettings.Diagnostics` with a visible reset. Follow the
   [.NET precedence model][precedence] for each feature. Start with
   defaults, apply valid saved values, then the explicit launch choice.
   Ignore invalid fields. Never save a launch override. Test a conflict,
   a reset and an unrelated settings edit across restarts.

## Evidence and privacy

Keep the [local logs][logs] from [#144][operations]. If a support option
needs a new event, review its fixed name and outcome separately.
Exclude arguments, media paths and raw errors. [Windows auditing][audit]
can record arguments in plain text. Never accept secrets on the command
line. Review crash reports for paths before sharing excerpts. Keep
tracing and dumps separate under [#145][diagnostics].

[PR #336][caption] stops late caption updates after the editor closes (see
[#243][exit]). The [Settings exit][restore] has no confirmed cause.
On abnormal exit the driver keeps available `crash.log` and
`logs/operations.log` from the isolated folder locally under [#247][guard].
Keep the stop on failure. Do not upload these files automatically.

[app]: ../ClipChopper/Applications/ClipChopper.WinUIApp/App.xaml.cs
[parser]: ../ClipChopper/Applications/ClipChopper.WinUIApp/CommandLine/LaunchOptionsParser.cs
[session]: ../ClipChopper/Applications/ClipChopper.WinUIApp/Startup/StartupSession.cs
[controls]: ../ClipChopper/Applications/ClipChopper.WinUIApp/Editor/PlaybackControls.cs
[driver]: ../ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/Driver/UiTestMode.cs
[startup]: ../ClipChopper/Libraries/ClipChopper.FFmpegSetup/FFmpegStartup.cs
[lookup]: ../ClipChopper/Libraries/ClipChopper.FFmpegSetup/FFmpegInstallation.cs
[setup]: Clip%20Chopper%20-%20Setup%20and%20Saving.md#ffmpeg
[tests]: ../ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/Tests/Startup/LaunchModeTests.cs
[logs]: Clip%20Chopper%20-%20Setup%20and%20Saving.md#save-errors-and-crash-reports
[firefox]: https://support.mozilla.org/en-US/kb/diagnose-firefox-issues-using-troubleshoot-mode
[code]: https://code.visualstudio.com/docs/configure/command-line
[precedence]: https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration-providers#command-line-configuration-provider
[audit]: https://learn.microsoft.com/en-us/windows-server/identity/ad-ds/manage/component-updates/command-line-process-auditing
[operations]: https://github.com/StableForge/clip-chopper/issues/144
[diagnostics]: https://github.com/StableForge/clip-chopper/issues/145
[exit]: https://github.com/StableForge/clip-chopper/issues/243
[caption]: https://github.com/StableForge/clip-chopper/pull/336
[restore]: https://github.com/StableForge/clip-chopper/issues/333
[guard]: https://github.com/StableForge/clip-chopper/issues/247
