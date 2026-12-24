# WinUI tests

The [tests](Tests/) cover the editor and its supporting code. UI tests drive the app on a hidden desktop with the player muted. Plain tests run without a desktop.

## Run the suite

The profile migration test runs `pwsh`. Put PowerShell 7.4 or later on `PATH`.

Use the [build prerequisites](../../../Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#build-from-source) and an unlocked Windows session. From the repository root, run one suite at a time in a normal PowerShell window. The tests share app settings.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
```

The [test project](ClipChopper.WinUIApp.UiTests.csproj) builds the app first. Look for screenshots and measurements in `ClipChopper/artifacts/ui-tests/`. Display scale and the Windows accent color can affect visual tests.

## Run a subset

For the same plain tests as [CI](../../../.github/workflows/unit-tests.yml), append `--filter "RequiresDesktop!=true"`. The [UI attributes](Infrastructure/) mark tests that need a desktop.

To run one class, append `--filter "FullyQualifiedName~ClassName"` to the command above. Replace `ClassName` with a class from [Tests](Tests/).
Each feature folder adds its name to the namespace. For example, `--filter "FullyQualifiedName~.Tests.Saving."` selects the [saving tests](Tests/Saving/).
If a saved filter uses a full test name, add the folder name between `Tests` and the class name.
Use `--list-tests` to see which cases the filter selects.

## Run the open, mark and save smoke tests

Run the smoke tests from the repository root.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --filter "Category=Smoke"
```

The smoke tests open a generated clip through a launch argument and mark a range in the editor.
[Save](Tests/Saving/QuickSaveTests.cs) writes beside the recording. [Save as](Tests/Saving/ShareSaveTests.cs) uses the file picker.
The tests use ffprobe to compare the first video packet of the trim with the source packet at the start mark.
They also check the duration of each output.

To check the physical shortcut, use a clean test profile and a video with two audio tracks.
Mark a range and select **Save**. Press `Ctrl+S` with the same marks.
Expect one trim per action in the source format, with both audio tracks. The second name ends in ` (1)` before the extension.
Open **Save as** and choose another folder. Expect one trim there too.

## Test a real cut and share copy

The [integration tests](Tests/Saving/SaveIntegrationTests.cs) use the FFmpeg tools from the build. They run without a desktop.
From the repository root, run the following command.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --filter "FullyQualifiedName~SaveIntegrationTests"
```

The routine tests use software encoders for real exports. In UI test mode the editor checks only CPU encoders with FFmpeg.
The regular editor still checks the available encoders in the background. Test discovery never starts an encoder.

## Run the NVIDIA tests

Use an isolated Windows machine with H.264 and HEVC NVENC support and OpenCL for the cropped trim.
The hardware tests cover HEVC compression, encoder availability and Crop with one or two files.
The suite skips these tests by default. If you enable them, a missing required encoder or a timeout fails the run.

```powershell
$previous = $env:CLIPCHOPPER_TEST_NVENC
try {
    $env:CLIPCHOPPER_TEST_NVENC = '1'
    dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --filter "Hardware=NVENC"
} finally {
    $env:CLIPCHOPPER_TEST_NVENC = $previous
}
```

If Windows logs a new NVIDIA driver error or Explorer hang, the test host blocks further launches.
It also stops after a failed editor shutdown. Check the Windows logs and `ClipChopper/artifacts/ui-tests/processes-*.log` before another run.
The process log covers editor launches and tools that the test host starts directly.

If an editor with isolated settings exits with a nonzero code, look in `ClipChopper/artifacts/ui-tests/editor-<pid>-<id>/`.
The [exit check](Infrastructure/EditorExit.cs) copies each available `crash.log` and `logs/operations.log` before cleanup.
Keep these files local. Crash reports can contain personal paths.

## Test More with the keyboard

The [hidden test](Tests/Settings/SettingsWindowTests.cs) sends activation notifications and uses UI Automation.
It cannot test physical input or the appearance of the backdrop. For a manual test in the editor, use these steps.

1. Open More. Press Alt+Tab to switch to another app and return. Make sure that More closed.
2. Reopen More. Press Space on Settings. Select Appearance and toggle Mica Alt with Space.
   Compare the backdrop with the editor active before and after the change. Repeat with Windows transparency off.
3. Switch away and back again. Make sure that Mica Alt keeps its state.
   With System selected, change the Windows theme. Inspect the editor, Settings, Advanced Save, their title bars and an open dialog.
4. Repeat with one mouse click per command.
5. Open a video and pause it. Repeat the keyboard steps. Space must change only the focused option.
   The video must stay paused.

## Skips and debugging

Without an interactive desktop, UI tests skip. A normal run skips the administrator cases. With administrator rights, the runner skips the normal UI cases. See the [session rules](Infrastructure/UiEnvironment.cs).

To test the file pickers as administrator, run the suite above first. Then open PowerShell as administrator in the same repository root and reuse the build.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --no-build --filter "FullyQualifiedName~AdminPickerTests"
```

For manual debugging, set `$env:CLIPCHOPPER_UITEST_VISIBLE = '1'` before the run. Leave the mouse and keyboard alone during the run. Use `Remove-Item Env:CLIPCHOPPER_UITEST_VISIBLE` to restore [hidden mode](Driver/UiTestMode.cs).

## Add a UI test

Use the [UI collection](Infrastructure/UiTestCollection.cs) and [test attributes](Infrastructure/). Launch the app through [ClipChopperApp](Driver/ClipChopperApp.cs). Use UI Automation without simulated input or focus changes. See the [driver rules](Tests/TestHost/DriverRulesTests.cs).

Keep Windows calls in [Platform](Platform/) and list the APIs for CsWin32 in [NativeMethods.txt](NativeMethods.txt).
