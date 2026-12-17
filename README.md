# Clip Chopper

[![Latest release](https://img.shields.io/github/v/release/valery-kirichenko/clip-chopper)](https://github.com/valery-kirichenko/clip-chopper/releases/latest)
[![CodeQL](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml)
[![Wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/valery-kirichenko/clip-chopper/wiki)
[![Source license](https://img.shields.io/github/license/valery-kirichenko/clip-chopper?label=source%20license)](LICENSE)

Clip Chopper trims videos on Windows. A standard trim copies the original video and audio without re-encoding.

[Download the latest release](https://github.com/valery-kirichenko/clip-chopper/releases/latest)

Choose Open Folder and select a video. Mark the start and end of the clip. Press `Ctrl+S` and save the clip under a new name.

In the development build, **Re-encode** also writes a share copy next to the trim. For example, saving `clip.mkv` creates `clip.share.mp4`.
If that name exists, the app adds a number. The share copy mixes all audio tracks into one AAC track. The Audio page choices do not apply yet.
For the trim alone, choose **Advanced Save → Video → Keep as is**. With Crop on, Save writes only the cropped video.

![Clip Chopper editor](https://user-images.githubusercontent.com/3050013/121750730-9c2eda00-cb15-11eb-8042-cdc6d01ad8a9.png)

## Build from source

On Windows, install the .NET 10 SDK. Run this command in PowerShell from the repository root.

```powershell
dotnet build ClipChopper/Applications/ClipChopper.WinUIApp/ClipChopper.WinUIApp.csproj -c Release -p:Platform=x64 -r win-x64
```

Start `ClipChopper.exe` in `ClipChopper/artifacts/bin/ClipChopper.WinUIApp/release_win-x64/`.
The app needs the Windows App Runtime listed in the [installer](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Setup.iss).
See the [test guide](ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/README.md) to run the suite.

### FFmpeg

The [download script](ClipChopper/Scripts/Get-FFmpeg.ps1) checks the FFmpeg archive against the SHA-256 in [Directory.Build.props](ClipChopper/Directory.Build.props). To download it again, run this command.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ClipChopper/Scripts/Get-FFmpeg.ps1 -Destination ClipChopper/Applications/ClipChopper.WinUIApp/FFmpeg -Force
```

For an offline build, copy `ClipChopper/Applications/ClipChopper.WinUIApp/FFmpeg/` from a checkout of the same revision that built successfully. Include `ffmpeg-version.txt`.

### Installer

Install Inno Setup 6 and put `ISCC.exe` on PATH. Use a clone with Git history and tags.
Start with empty `Installer/publish` and `Installer/bin` folders. Run these commands from the repository root.

```powershell
$app = 'ClipChopper/Applications/ClipChopper.WinUIApp'
dotnet publish "$app/ClipChopper.WinUIApp.csproj" -c Release -p:Platform=x64 -r win-x64
if ($LASTEXITCODE) { throw 'Publish failed.' }
ISCC.exe "$app/Installer/Setup.iss"
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
./ClipChopper/Tests/Installer/Test-Installer.ps1
```

MinVer reads the release tag, such as `v2.1.0`. Publish generates `Installer/bin/BuildInfo.iss` for [Setup](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Setup.iss). Keep it until compilation finishes. The installer goes to `Installer/bin/ClipChopper-<version>.exe`.

To test upgrade decisions without running setup, compile [TestUpgrade.pas](ClipChopper/Tests/Installer/TestUpgrade.pas) with Free Pascal and run the test executable. The app build does not need Free Pascal.

## License

The [MIT License](LICENSE) covers the original Clip Chopper source code.
Third-party components retain their own licenses.

Setup summarizes the licenses before installation. **View full terms** opens the Windows App SDK and Windows ML licenses.
The [Windows SDK terms](https://learn.microsoft.com/en-us/legal/windows-sdk/license) cover `Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll`. You can cancel before removal.
Before silent setup, read the Windows SDK terms at the link above. Publish writes the other Microsoft licenses to `Installer/bin/MicrosoftTerms.txt`.
Pass `/AcceptMicrosoftTerms=yes` to accept them. Upgrades still ask before removal. During a silent upgrade, `/SUPPRESSMSGBOXES` declines removal and stops setup.

The Windows installer includes `ThirdPartyNotices.txt`. Publish collects [package notices](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Write-ThirdPartyNotices.ps1) from the local NuGet cache and adds [license texts and source links](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Notices.txt).
After a dependency update, review the notices against the published files. If a package lacks a license file, include its version and terms in the supplement.

### FFmpeg license

The [Gyan shared build](https://www.gyan.dev/ffmpeg/builds/) used for development is under
the [GNU General Public License version 3](https://www.gnu.org/licenses/gpl-3.0.html).
If you redistribute FFmpeg, follow the [license terms for your build](https://ffmpeg.org/legal.html).

## FAQ

- **Which download do I need?** Choose the numbered WinUI installer. See [Installation](https://github.com/valery-kirichenko/clip-chopper/wiki/Installation-and-requirements).
- **How do I trim a video?** Mark the start and end, then press `Ctrl+S`. See [Using the app](https://github.com/valery-kirichenko/clip-chopper/wiki/Using-the-app).
- **Why does drag and drop fail?** Start the editor without administrator rights. See [Known limitations](https://github.com/valery-kirichenko/clip-chopper/wiki/Known-limitations-and-FAQ).

## Set up FFmpeg for v2.1

The v2.1 installer leaves FFmpeg out. Start Clip Chopper without administrator rights. If the app cannot find FFmpeg, choose one of these options.

- **Download and install** gets Gyan's latest stable Windows x64 shared build from GitHub. The app checks its size, SHA-256 and DLLs before installation. It leaves existing files alone.
- **Choose folder** uses the `bin` folder of a shared build you trust.
- **Download manually** opens the releases page. Copy the contents of `bin` from the `full_build-shared` ZIP to the path shown. Select **Retry**.

If a new build is incompatible, try the tested version shown in the window. You can [select a release](ClipChopper/Libraries/ClipChopper.Configuration/README.md) in settings. The app does not update FFmpeg in the background.

## Settings and upgrades

See [Settings](https://github.com/valery-kirichenko/clip-chopper/wiki/Settings) for user choices and [the technical guide](ClipChopper/Libraries/ClipChopper.Configuration/README.md) for keys, defaults and validation.

### Import settings from v1.5 or v2.0

Close the app. From the repository root, run the [one-time import](ClipChopper/Scripts/Copy-RegistrySettings.ps1) with PowerShell 7.4 or later.

```powershell
pwsh -NoProfile -File .\ClipChopper\Scripts\Copy-RegistrySettings.ps1
```

The script copies missing folder and sort values. It keeps existing settings and leaves the registry unchanged.
