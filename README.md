# Clip Chopper

[![Latest release](https://img.shields.io/github/v/release/valery-kirichenko/clip-chopper)](https://github.com/valery-kirichenko/clip-chopper/releases/latest)
[![CodeQL](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml)
[![Wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/valery-kirichenko/clip-chopper/wiki)
[![Source license](https://img.shields.io/github/license/valery-kirichenko/clip-chopper?label=source%20license)](https://github.com/valery-kirichenko/clip-chopper/issues/66#issuecomment-7745393609)

Clip Chopper trims videos on Windows. A standard trim copies the original video and audio without re-encoding.

[Download latest release](https://github.com/valery-kirichenko/clip-chopper/releases/latest)

![main](https://user-images.githubusercontent.com/3050013/121750730-9c2eda00-cb15-11eb-8042-cdc6d01ad8a9.png)

## Build from source

You need Windows, the .NET 10 SDK, and PowerShell. Build the app with this command:

```powershell
dotnet build ClipChopper\Applications\ClipChopper.WinUIApp\ClipChopper.WinUIApp.csproj -c Release -p:Platform=x64
```

The build puts `ClipChopper.exe` in `ClipChopper/artifacts/bin/ClipChopper.WinUIApp/release/`.
All projects share the build properties in `ClipChopper/Directory.Build.props` and the package versions in `ClipChopper/Directory.Packages.props`.

To run the UI tests, see `ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/README.md`.

### FFmpeg

The repository does not contain the FFmpeg files. The first build downloads them into `ClipChopper\Applications\ClipChopper.WinUIApp\FFmpeg`. A later build skips the download, because the file `ffmpeg-version.txt` in that folder holds the version that the build needs.

The build runs the script `ClipChopper\Scripts\Get-FFmpeg.ps1`. The script uses this build:

- Vendor: gyan.dev, version 9.0.2, `full_build` with shared libraries.
- URL: <https://github.com/GyanD/codexffmpeg/releases/download/9.0.2/ffmpeg-9.0.2-full_build-shared.zip>
- SHA-256: `8D31E162F1616E37AAB3FA2DB991B97E1B8DBEB1C8465FD81A81BE16FF91B328`

If the SHA-256 of the download is different, the script stops with an error. It copies only `ffmpeg.exe`, `ffprobe.exe`, and the DLL files from the `bin` folder of the archive.

To run the script by hand, use this command from the root of the repository:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ClipChopper\Scripts\Get-FFmpeg.ps1
```

Add `-Force` to download again. Add `-Destination <folder>` to use another folder.

To set up the files offline, download the zip on another computer. Copy `ffmpeg.exe`, `ffprobe.exe`, and all DLL files from the `bin` folder of the zip into the `FFmpeg` folder of the app. Then create the file `ffmpeg-version.txt` in that folder with the text `9.0.2`. The build then makes no download.

### Installer

Publish the app for `win-x64` to `ClipChopper/Applications/ClipChopper.WinUIApp/Installer/publish`. Compile [Setup.iss](ClipChopper/Applications/ClipChopper.WinUIApp/Installer/Setup.iss) with Inno Setup. The installer goes to `Installer/bin`.

### FFmpeg license

This FFmpeg build is licensed under the GPL version 3. The source code and the license are on <https://www.gyan.dev/ffmpeg/builds/> and <https://ffmpeg.org/>.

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
