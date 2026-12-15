# ClipChopper.WinUIApp.UiTests

UI automation tests for the WinUI app.

## What the tests do

The tests start the built app and open a generated test clip with the `--open` option. They mark a range, read the state of the main controls through UI Automation, and save screenshots of the window. The library FlaUI (UIA3) drives the app. By default, the app runs on a hidden desktop, so the tests show no window on your desktop.

## Requirements

- A Windows desktop session. The normal tests need a test host without administrator rights. The test `AdminPickerTests` needs a test host that runs as administrator.
- The .NET 10 SDK.

The first build downloads FFmpeg, as for the app. The tests use it to make the test clip.

## Run

Run this command from the repository root:

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
```

The command builds the app with the runtime identifier `win-x64` first. The test run itself takes about 10 to 20 seconds.

## Administrator test

`PickerTests` opens and cancels all three dialogs in a normal session. `AdminPickerTests` checks that the three file pickers open when the app runs as administrator (#60). It runs only when the test host runs as administrator. In a normal session, it skips. To run it, use two PowerShell windows. A PowerShell window that runs as administrator starts in `C:\Windows\System32`, so in both windows go to the repository root first:

```powershell
cd <path to the repository root>
```

Build in a normal window. The build uses the Debug configuration:

```powershell
dotnet build ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
```

Then run the test in the window that runs as administrator. The `--no-build` flag with no `-c` option uses the Debug output of that build:

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --no-build --filter "FullyQualifiedName~AdminPickerTests"
```

The test host runs as administrator, so the app that it starts also runs as administrator. No UAC prompt shows. By default, the three dialogs open and close on the hidden desktop.

## Hidden mode

By default, the test run starts the app on a separate desktop object. A desktop object is a separate set of windows in the window station of the user. The app window is on a desktop that you do not see and that gets no input. So the app shows no window on your desktop and cannot take your focus. The taskbar lists only the windows of your own desktop, so it does not list the app window. The tests find the window on that desktop, drive it through UI Automation, and take screenshots of it.

With the option `--ui-test`, the app also does four things. It shows its window without activation (`WS_EX_NOACTIVATE`), it sets the volume of its player to 0 before any audio opens, it disconnects the volume slider from the player, and it publishes the mute status in the `ItemStatus` of the volume slider. The app refreshes that status when a video finishes opening. The test `NeverTakesForeground` checks the no-activate window style in both modes. The test `KeepsPlayerMutedInTestMode` checks that the player stays muted after the video opens and after UI Automation sets the slider to its maximum. The slider keeps its usual colors for the track tests. No automated test measures the sound on the audio device.

To start the app on your own desktop, set the environment variable `CLIPCHOPPER_UITEST_VISIBLE` to `1`. Remove the variable to return to the hidden mode. In PowerShell:

```powershell
$env:CLIPCHOPPER_UITEST_VISIBLE = '1'
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
Remove-Item Env:CLIPCHOPPER_UITEST_VISIBLE
```

Both modes start the app with the option `--ui-test`. The only difference between the modes is the desktop.

## What you see

In the hidden mode, nothing appears on your desktop. In the visible mode, app windows open at position 100, 100 with size 1280 x 720 in physical screen pixels. The app does not take the focus in either mode. The track color test uses a window at position 0, 0 with a size of 1280 x 720 logical pixels. At 125% this needs 1600 x 900 physical pixels. At 150% it needs 1920 x 1080. If the screen is too small, the window size or volume slider check can fail. The pixel samples for #36 ran at 100% only. The test host is per-monitor DPI aware, so the UI Automation bounds and the screenshots use physical pixels. The sample regions come from element bounds and the window DPI, so the checks follow the display scale. In the visible mode, the tests passed at 100% and at 150% (issue #68). The hidden mode ran at a display scale of 100% only. No hidden run at 150% exists. At a higher scale, the app content is larger, so less of it fits in the window. In the visible mode, do not use the mouse or the keyboard during the run. The app has keyboard shortcuts: J, K, L, Space, and the arrow keys seek or play the video. A key press or a click in the app window can make a test fail. Do not use the app window while the tests run. Each test closes its window. A failed test closes it too.

## Output

The tests write these files to `artifacts/ui-tests` in the repository root. Git ignores this folder.

- `opened.png`: the window after the test clip opened.
- `marked.png`: the window after the test marked the start and the end.
- `foreground.png`: the window at the end of the focus test.
- `muted.png`: the window at the end of the mute test.
- `range-Light.png` and `range-Dark.png`: the window with a marked range in each theme.
- `range-Light.txt` and `range-Dark.txt`: the colors and the contrast ratio that the test measured on the range.
- `range-Dark-contrast.png`: the window that the dark theme contrast test checks.
- `track-Light.png` and `track-Dark.png`: the window that the track color test checks in each theme.
- `track-Light.txt` and `track-Dark.txt`: the track colors that the test measured on the seek slider and on the volume slider.
- `track-area-Light.png` and `track-area-Dark.png`: the control area of the window (the timeline and the volume slider) from the track color test.

## Launch options

The app has four options for tests: `--theme Light|Dark`, `--open <path>`, `--expose-range`, and `--ui-test`. The option `--expose-range` makes the app publish the marked range in the `ItemStatus` of the seek slider. `ClipChopperApp` sets it by default. The option `--ui-test` makes the app show its window without activation, set the player volume to 0, and disconnect the volume slider from the player. It also makes the app publish `Muted` or `NotMuted` in the `ItemStatus` of the volume slider. `ClipChopperApp` always sets it, in the hidden mode and in the visible mode. The options are off by default and have no effect on a normal start.

The names live in `ClipChopper/Applications/ClipChopper.WinUIApp/CommandLine/LaunchOptionNames.cs`. The app reads the command line once, with `LaunchOptionsParser`, and keeps the result in a `LaunchOptions` record. The parser ignores unknown arguments and bad values. If an option repeats, the last valid value wins.

The `.csproj` of the test project lists four files of that folder and two files of the `Automation` folder (`RangeStatusFormat` and `MuteStatusFormat`) one by one, so the tests use the same names, the same `LaunchTheme` enum, the same range format, and the same mute texts. `LaunchArguments` builds the command line from a `LaunchOptions` record. To add an option, change `LaunchOptions`, `LaunchOptionNames`, `LaunchOptionsParser`, and `LaunchArguments`, and add a parser test.

## Write a new test

Start the app only through `ClipChopperApp`. This class holds the launch arguments, the window position, and the window size.

```csharp
using var app = ClipChopperApp.Launch(new AppLaunchOptions { OpenFile = path, Theme = LaunchTheme.Dark });
app.Page.WaitUntilOpened(TimeSpan.FromSeconds(20));
using var shot = app.Capture("my-screenshot");
```

Use `app.Page` to find controls, to seek, to mark, and to read the state. Mark a test with `[UiFact]` or `[UiTheory]` and put it in the collection `UI`. Mark a test that must run as administrator with `[AdminUiTheory]`.

The test project uses Microsoft.Windows.CsWin32 to generate Win32 declarations at build time. List the required APIs in `NativeMethods.txt`. Keep calls to Windows in `Platform/`. The driver rule also scans `NativeMethods.txt` for forbidden calls.

Drive the app with UI Automation patterns and property reads only. Do not use `Click()`, `Mouse`, `Keyboard`, `Focus()`, `FocusNative()`, `SetFocus`, `SetActiveWindow`, `SetForeground()`, or the FlaUI `Capture` methods. They move the cursor, send keys, or take the focus of the user. The test `DriverRulesTests.UsesNoSimulatedInput` fails if a `.cs` file of the test project holds one of these texts: `.Click(`, `.DoubleClick(`, `.RightClick(`, `.Focus()`, `.FocusNative(`, `SetFocus`, `SetActiveWindow`, `Mouse.`, `Keyboard.`, `SetForeground`, `SendInput`, `SetCursorPos`, `keybd_event`, `mouse_event`, `FlaUI.Core.Input`, or `FlaUI.Core.Capturing`. It also fails if the `.csproj` file holds `FlaUI.Core.Input` or `FlaUI.Core.Capturing`. The test is a text scan, so it cannot see a call through reflection or through another assembly.

## Skips

If the test host runs as administrator, the normal tests skip. If it does not, the administrator test skips. If no interactive desktop exists, the UI tests and the administrator tests skip, but the plain tests still run. A skip is not a pass. A locked screen also skips the tests, because the input desktop is not available then. The tests do not check a remote desktop session. CI does not run these tests.

The tests of the audio track labels, the launch option parser, the command line builder, the command line text, the range format, the size conversion, the luminance measurement, and the driver rules are plain `[Fact]` and `[Theory]` tests. They run without a desktop. To run only them, use this command:

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --filter "FullyQualifiedName~AudioTrackLabelTests|FullyQualifiedName~LaunchOptionsParserTests|FullyQualifiedName~LaunchArgumentsTests|FullyQualifiedName~RangeStatusFormatTests|FullyQualifiedName~CommandLineTextTests|FullyQualifiedName~DriverRulesTests|FullyQualifiedName~CaptureRegionsTests|FullyQualifiedName~CaptureLuminanceTests"
```

## Notes

- The app builds with the runtime identifier `win-x64`. Without it, the app can fail to start from a deep folder path, for example a git worktree.
- The Debug build of the app writes the Flyleaf log to `C:\Flyleaf\log.txt`.
- In the dark theme, the test `MarkedRangeIsVisibleInDarkTheme` asserts a range contrast of 2.5 or more against the track (#36). The light theme has no contrast check, because #36 does not change it. Both themes check that the range starts at the marked position.
- The dark theme contrast check depends on the Windows accent color. The threshold is 2.5, and a custom dark accent can fail it even with the fix.
- The test `InactiveTrackColorMatchesVolumeSlider` checks that the inactive track of the volume slider has the color of the seek slider track in both themes (#36). It samples one pixel on each track, away from the thumb and from the marked range.
