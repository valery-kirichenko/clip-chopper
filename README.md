# Clip Chopper

[![Release]][latest] [![Unit tests on master]][ci] [![CodeQL on master]][scan]

Clip Chopper trims videos on Windows. A standard trim copies the original video and audio without re-encoding.

## Make your first clip

1. [Download the Windows installer][latest] and follow the [installation steps](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#installation).
2. Start Clip Chopper. If it asks for FFmpeg, follow the [setup guide](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#ffmpeg).
3. Choose **Open Folder** and select a video.
4. Mark the start and end of the clip. Press `Ctrl+S` to save it.

## Guides

[![GitHub wiki](https://img.shields.io/badge/wiki-guides-0969da)](https://github.com/StableForge/clip-chopper/wiki)

- [Setup, upgrades and saving](Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md)
- [Set a file size limit in 2.3][target-size]
- [Build, tests and installer](Docs/Clip%20Chopper%20-%20Build%20and%20Test.md)
- [Known limitations and FAQ](https://github.com/StableForge/clip-chopper/wiki/Known-limitations-and-FAQ)

## License

[![MIT license for the original source code](https://img.shields.io/github/license/StableForge/clip-chopper?label=source%20license)](LICENSE)

The MIT license covers the original source code.
See [third-party licenses][third-party] for other components.

[third-party]: Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#licenses
[target-size]: Docs/Clip%20Chopper%20-%20Setup%20and%20Saving.md#target-size

[release]: https://img.shields.io/github/v/release/StableForge/clip-chopper
[unit tests on master]: https://github.com/StableForge/clip-chopper/actions/workflows/unit-tests.yml/badge.svg?branch=master
[latest]: https://github.com/StableForge/clip-chopper/releases/latest
[ci]: https://github.com/StableForge/clip-chopper/actions/workflows/unit-tests.yml?query=branch%3Amaster
[codeql on master]: https://github.com/StableForge/clip-chopper/actions/workflows/codeql-analysis.yml/badge.svg?branch=master
[scan]: https://github.com/StableForge/clip-chopper/actions/workflows/codeql-analysis.yml?query=branch%3Amaster
