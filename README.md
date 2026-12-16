# Clip Chopper

[![Latest release](https://img.shields.io/github/v/release/valery-kirichenko/clip-chopper)](https://github.com/valery-kirichenko/clip-chopper/releases/latest)
[![CodeQL](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml)
[![Wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/valery-kirichenko/clip-chopper/wiki)
[![Source license](https://img.shields.io/github/license/valery-kirichenko/clip-chopper?label=source%20license)](LICENSE)

Clip Chopper trims videos on Windows. A standard trim copies the original video and audio without re-encoding.

[Download the latest release](https://github.com/valery-kirichenko/clip-chopper/releases/latest)

Choose Open Folder and select a video. Mark the start and end of the clip. Press `Ctrl+S` and save the clip under a new name.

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

The first build downloads FFmpeg and verifies the archive against the SHA-256 in [Get-FFmpeg.ps1](ClipChopper/Scripts/Get-FFmpeg.ps1). To download it again, run this command.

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

MinVer reads the release tag, such as `v2.1.0`. [Setup](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Setup.iss) reads the app version and writes `ClipChopper-<version>.exe` to `Installer/bin`.

## License

The [MIT License](LICENSE) covers the original Clip Chopper source code.
Third-party components retain their own licenses.

### FFmpeg license

The [Gyan shared build](https://www.gyan.dev/ffmpeg/builds/) used for development is under
the [GNU General Public License version 3](https://www.gnu.org/licenses/gpl-3.0.html).
If you redistribute FFmpeg, follow the [license terms for your build](https://ffmpeg.org/legal.html).

## FAQ

- **Which download do I need?** Choose the numbered WinUI installer. See [Installation](https://github.com/valery-kirichenko/clip-chopper/wiki/Installation-and-requirements).
- **How do I trim a video?** Mark the start and end, then press `Ctrl+S`. See [Using the app](https://github.com/valery-kirichenko/clip-chopper/wiki/Using-the-app).
- **Why does drag and drop fail?** Start the editor without administrator rights. See [Known limitations](https://github.com/valery-kirichenko/clip-chopper/wiki/Known-limitations-and-FAQ).

## Set up FFmpeg for v2.1

The v2.0 installer includes FFmpeg. For v2.1, install it separately before you play or save a clip.

1. In **Set up FFmpeg**, select **Get the latest FFmpeg release**. Choose the Windows x64 shared ZIP. On Gyan's page, look for `full_build-shared`.
2. Extract the ZIP. Copy the contents of `bin` to the folder shown in the app.
3. Select **Retry**. If the build is incompatible, try the tested version shown in the window. Leave PATH unchanged.

To change the link, tested version or folders, edit [ffmpeg.json](ClipChopper/Applications/ClipChopper.WinUIApp/ffmpeg.json) next to the executable and restart or select **Retry**.
Folders are relative to `%LOCALAPPDATA%` and `%ProgramFiles%`. An administrator launch skips the user folder.
Changing the version label does not change the DLLs that the player supports.

## Remember the output file type

In **Advanced Save > Output**, choose the default file type. **Same as source** uses the type of the current clip.
The Save dialog can override this choice for one clip. Video and Audio choices still have no effect on Save.

On the first change, the app creates `%LOCALAPPDATA%\ClipChopper\settings.json`. It reads [OutputExtension](ClipChopper/Libraries/ClipChopper.Configuration/UserSettings.cs) at startup.
If the value is missing or unsupported, the app uses **Same as source**. If the file is invalid, repair it before you save a new default.
User settings cannot override [FFmpeg setup](ClipChopper/Applications/ClipChopper.WinUIApp/FFmpegInstallation.cs). The player tries the development build, then the user folder and then the machine folder.
