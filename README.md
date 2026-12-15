# Clip Chopper

[![Latest release](https://img.shields.io/github/v/release/valery-kirichenko/clip-chopper)](https://github.com/valery-kirichenko/clip-chopper/releases/latest)
[![CodeQL](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml)
[![Wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/valery-kirichenko/clip-chopper/wiki)
[![Source license](https://img.shields.io/github/license/valery-kirichenko/clip-chopper?label=source%20license)](LICENSE)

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

To build the installer, publish the app first. Then compile `ClipChopper\Applications\ClipChopper.WinUIApp\Installer\Setup.iss` with Inno Setup. The installer takes the FFmpeg files from the `publish\FFmpeg` folder.

## License

The [MIT License](LICENSE) covers the original Clip Chopper source code.
Third-party components retain their own licenses.

### FFmpeg license

The player loads the shared libraries from the [Gyan FFmpeg build](https://www.gyan.dev/ffmpeg/builds/) into the app process.
We distribute the app with these libraries under the [GNU General Public License version 3](https://www.gnu.org/licenses/gpl-3.0.html).

If you redistribute this build, include the license texts and notices and provide access to the corresponding source.
This includes the required library sources, patches and build scripts.
The [upstream FFmpeg source](https://github.com/FFmpeg/FFmpeg/tree/n9.0.2) is only part of that source.

## FAQ

- **Which download do I need?** Choose the numbered WinUI installer. See [Installation](https://github.com/valery-kirichenko/clip-chopper/wiki/Installation-and-requirements).
- **How do I trim a video?** Mark the start and end, then press `Ctrl+S`. See [Using the app](https://github.com/valery-kirichenko/clip-chopper/wiki/Using-the-app).
- **Why does drag and drop fail?** Start the editor without administrator rights. See [Known limitations](https://github.com/valery-kirichenko/clip-chopper/wiki/Known-limitations-and-FAQ).
