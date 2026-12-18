# Clip Chopper

[![Latest release]][latest] [![Unit tests on master]][ci] [![CodeQL]][analysis]

Clip Chopper trims videos on Windows. A standard trim copies the original video and audio without re-encoding.

## Make your first clip

1. Download the installer from the latest release and follow the [installation steps](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#installation).
2. Start Clip Chopper. If it asks for FFmpeg, follow the [setup guide](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#ffmpeg).
3. Choose **Open Folder** and select a video.
4. Mark the start and end of the clip. Press `Ctrl+S` to save it.

## Guides

[![GitHub wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/valery-kirichenko/clip-chopper/wiki)

- [Setup, upgrades and saving](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md)
- [Build, tests and installer](Docs/Clip%20Chopper%20-%20Build%20and%20Test.md)
- [Known limitations and FAQ](https://github.com/valery-kirichenko/clip-chopper/wiki/Known-limitations-and-FAQ)

## License

[![MIT license for the original source code](https://img.shields.io/github/license/valery-kirichenko/clip-chopper?label=source%20license)](LICENSE)

The MIT license covers the original source code.
See [third-party licenses][third-party] for other components.

[third-party]: Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#licenses

[latest release]: https://img.shields.io/github/v/release/valery-kirichenko/clip-chopper
[unit tests on master]: https://github.com/valery-kirichenko/clip-chopper/actions/workflows/unit-tests.yml/badge.svg?branch=master
[latest]: https://github.com/valery-kirichenko/clip-chopper/releases/latest
[ci]: https://github.com/valery-kirichenko/clip-chopper/actions/workflows/unit-tests.yml?query=branch%3Amaster
[codeql]: https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg?branch=master
[analysis]: https://github.com/valery-kirichenko/clip-chopper/actions/workflows/codeql-analysis.yml?query=branch%3Amaster
