# WinUI tests

The [tests](Tests/) cover the editor and its supporting code. UI tests drive the app on a hidden desktop with the player muted. Plain tests run without a desktop.

## Run the suite

Use the [build prerequisites](../../../Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#build-from-source) and an unlocked Windows session. From the repository root, run one suite at a time in a normal PowerShell window. The tests share app settings.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
```

The [test project](ClipChopper.WinUIApp.UiTests.csproj) builds the app first. Look for screenshots and measurements in `ClipChopper/artifacts/ui-tests/`. Display scale and the Windows accent color can affect visual tests.

## Run a subset

For the same plain tests as [CI](../../../.github/workflows/unit-tests.yml), append `--filter "RequiresDesktop!=true"`. The [UI attributes](Infrastructure/) mark tests that need a desktop.

To run one class, append `--filter "FullyQualifiedName~ClassName"` to the command above. Replace `ClassName` with a class from [Tests](Tests/).
Use `--list-tests` to see which cases the filter selects.

## Test a real cut and share copy

The [integration tests](Tests/SaveIntegrationTests.cs) use the FFmpeg tools from the build. They run without a desktop.
From the repository root, run the following command.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --filter "FullyQualifiedName~SaveIntegrationTests"
```

Both cases cut a generated clip and inspect the output with ffprobe. One uses the CPU.
If FFmpeg reports that the NVIDIA device or driver cannot encode a test frame, only the case with the default profile skips.

## Skips and debugging

Without an interactive desktop, UI tests skip. A normal run skips the administrator cases. With administrator rights, the runner skips the normal UI cases. See the [session rules](Infrastructure/UiEnvironment.cs).

To test the file pickers as administrator, run the suite above first. Then open PowerShell as administrator in the same repository root and reuse the build.

```powershell
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64 --no-build --filter "FullyQualifiedName~AdminPickerTests"
```

For manual debugging, set `$env:CLIPCHOPPER_UITEST_VISIBLE = '1'` before the run. Leave the mouse and keyboard alone during the run. Use `Remove-Item Env:CLIPCHOPPER_UITEST_VISIBLE` to restore [hidden mode](Driver/UiTestMode.cs).

## Add a UI test

Use the [UI collection](Infrastructure/UiTestCollection.cs) and [test attributes](Infrastructure/). Launch the app through [ClipChopperApp](Driver/ClipChopperApp.cs). Use UI Automation without simulated input or focus changes. See the [driver rules](Tests/DriverRulesTests.cs).

Keep Windows calls in [Platform](Platform/) and list the APIs for CsWin32 in [NativeMethods.txt](NativeMethods.txt).
