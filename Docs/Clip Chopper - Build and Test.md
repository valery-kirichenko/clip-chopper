# Clip Chopper - Build and Test

[Build from source](#build-from-source) · [FFmpeg](#ffmpeg) · [Tests](#tests) · [Installer](#installer) · [Licenses](#licenses)

## Build from source

On Windows, install the .NET 10 SDK. To run the app, install the x64 Windows App Runtime for the [Windows App SDK version](../ClipChopper/Directory.Packages.props) that the project uses.
Run the commands in this guide in PowerShell from the repository root.

```powershell
dotnet build ClipChopper/Applications/ClipChopper.WinUIApp/ClipChopper.WinUIApp.csproj -c Release -p:Platform=x64 -r win-x64
```

Start `ClipChopper.exe` in `ClipChopper/artifacts/bin/ClipChopper.WinUIApp/release_win-x64/`.

## FFmpeg

The build downloads the shared FFmpeg archive. The [download script](../ClipChopper/Scripts/Get-FFmpeg.ps1) checks its SHA-256 against [Directory.Build.props](../ClipChopper/Directory.Build.props).
To download it again, run this command.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ClipChopper/Scripts/Get-FFmpeg.ps1 -Destination ClipChopper/Applications/ClipChopper.WinUIApp/FFmpeg -Force
```

To reuse FFmpeg offline, copy `ClipChopper/Applications/ClipChopper.WinUIApp/FFmpeg/` from a successful build of the same revision. Include `ffmpeg-version.txt`.
For an installed copy of Clip Chopper, follow the [FFmpeg setup guide](Clip%20Chopper%20-%20Setup%20and%20Saving.md#ffmpeg).

## Tests

Build the solution and run the compression tests with x64.

```powershell
dotnet build ClipChopper/ClipChopper.sln -c Release -p:Platform=x64
dotnet test ClipChopper/Tests/ClipChopper.Compression.Tests -p:Platform=x64
```

The [WinUI test guide](../ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/README.md) covers the plain tests and the hidden desktop suite.

## Installer

Install Inno Setup 6 and put `ISCC.exe` on PATH. Use a clone with Git history and tags.
Start with empty `Installer/publish` and `Installer/bin` folders under the app project.

```powershell
$app = 'ClipChopper/Applications/ClipChopper.WinUIApp'
dotnet publish "$app/ClipChopper.WinUIApp.csproj" -c Release -p:Platform=x64 -r win-x64
if ($LASTEXITCODE) { throw 'Publish failed.' }
ISCC.exe "$app/Installer/Setup.iss"
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
./ClipChopper/Tests/Installer/Test-Installer.ps1
```

MinVer reads the release tag. The [publish target](../ClipChopper/Applications/ClipChopper.WinUIApp/ClipChopper.WinUIApp.csproj) generates `Installer/bin/BuildInfo.iss` for [Setup](../ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Setup.iss).
Keep this file until compilation finishes. The installer goes to `Installer/bin/ClipChopper-<version>.exe`.

The [installer test](../ClipChopper/Tests/Installer/Test-Installer.ps1) inspects the package without installing the app.
To test upgrade decisions separately, compile [TestUpgrade.pas](../ClipChopper/Tests/Installer/TestUpgrade.pas) with Free Pascal and run the test executable. The app build does not need Free Pascal.

## Licenses

The [MIT License](../LICENSE) covers the original Clip Chopper source code. Third-party components retain their own licenses.

Setup summarizes the licenses before installation. **View full terms** opens the Windows App SDK and Windows ML licenses.
The [Windows SDK terms](https://learn.microsoft.com/en-us/legal/windows-sdk/license) cover `Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll`.

Before silent setup, read the Windows SDK terms at the link above.
Read the Windows App SDK and Windows ML licenses in `Installer/bin/MicrosoftTerms.txt` from the publish step.
To accept them, pass `/AcceptMicrosoftTerms=yes`. Upgrades still ask before removal.
During a silent upgrade, `/SUPPRESSMSGBOXES` declines removal and [stops setup](../ClipChopper/Applications/ClipChopper.WinUIApp/Installer/InitializeSetup.iss).

The installer includes `ThirdPartyNotices.txt`. The [publish script](../ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Write-ThirdPartyNotices.ps1) collects package notices from the local NuGet cache and adds [license texts and source links](../ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Notices.txt).
After a dependency update, review the notices against the published files. If a package lacks a license file, include its version and terms in the supplement.

The [Gyan shared build][gyan] uses the [GNU General Public License version 3][gpl].
If you redistribute FFmpeg, follow the [license terms for your build][ffmpeg-license].

[gyan]: https://www.gyan.dev/ffmpeg/builds/
[gpl]: https://www.gnu.org/licenses/gpl-3.0.html
[ffmpeg-license]: https://ffmpeg.org/legal.html
