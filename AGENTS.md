# AGENTS.md

## Build and test

Use the [Windows build prerequisites](Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#build-from-source). Before you finish a task, run the Release x64 build and the [test suite](ClipChopper/Tests/ClipChopper.WinUIApp.UiTests/README.md) from the repository root.

```powershell
dotnet build ClipChopper/ClipChopper.sln -c Release -p:Platform=x64
dotnet test ClipChopper/Tests/ClipChopper.Compression.Tests -p:Platform=x64
dotnet test ClipChopper/Tests/ClipChopper.WinUIApp.UiTests -p:Platform=x64
```

- Specify x64. The [solution](ClipChopper/ClipChopper.sln) defaults to ARM64. Do not add a platform to the projects.
- Run UI tests on the hidden desktop, one suite at a time. Review skipped cases. [CI](.github/workflows/unit-tests.yml) runs compression tests and plain WinUI tests. Keep desktop tests local.
- Fix new warnings. Do not suppress them. See the [shared build settings](ClipChopper/Directory.Build.props).

## Project rules

- Keep [Domain](ClipChopper/Libraries/ClipChopper.Domain/) free of project references and packages for WinUI, FFmpeg, ExifTool or logging.
- Set NuGet versions in [Directory.Packages.props](ClipChopper/Directory.Packages.props). Omit `Version` from each `PackageReference`.
- For an FFmpeg update, change the version and SHA-256 together in [Directory.Build.props](ClipChopper/Directory.Build.props). The downloader and project read this file. The [CI workflows](.github/workflows/) use its hash in the FFmpeg cache key. Update any versioned links in the [build guide](Docs/Clip%20Chopper%20-%20Build%20and%20Test.md#ffmpeg). For a manual download in Windows PowerShell, always pass `-Destination`.
- Keep FFmpeg binaries, `artifacts/`, `bin/`, `obj/`, `.vs/`, `Installer/publish/` and `.claude/settings.local.json` out of Git.
- Keep guides short. Link to the code for exact behavior, package versions and test cases. In guides and comments, describe tests and components by purpose. Omit totals that can change.

## Branches and pull requests

Use a `vvasilyev/` branch and target `master`. Open an issue first. Use Conventional Commits for issue and PR titles.

| Prefix             | `type:` label                                      |
|--------------------|----------------------------------------------------|
| `feat`             | `Feature`                                          |
| `fix`              | `Bug`, or `Security` for a security defect         |
| `refactor`, `test` | `Code Maintenance`                                 |
| `docs`             | `Documentation`                                    |
| `perf`             | `Performance`                                      |
| `build`, `ci`      | `Infrastructure`                                   |
| `chore`            | `Code Maintenance` or `Infrastructure`, by content |
| `epic(vX.Y):`      | `Epic`                                             |
| `meta:`            | `Meta`                                             |
| `question(scope):` | `Discussion`                                       |

- Give each issue one `type:` label, one or two `area:` labels, one `priority:` label and at most one `status:` label.
- Give each PR one `type:` label, the areas and the milestone of its issues. Omit priority and status. See the [repository labels](https://github.com/valery-kirichenko/clip-chopper/labels).
- Follow the [PR template](.github/pull_request_template.md). End with one `Closes #N` line per issue.
