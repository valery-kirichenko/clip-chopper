# Clip Chopper - Setup and Saving

In Clip Chopper 2.3, **Save** writes one trim beside the recording by default.
For a second file or a size limit, use [Advanced Save](#advanced-save).

- [Installation](#installation) and [FFmpeg](#ffmpeg)
- [Upgrades](#upgrades)
- [Saving](#saving) and [Advanced Save](#advanced-save)
- [Target size](#target-size)
- [Audio tracks](#audio-tracks) and [Crop](#crop)
- [File names and preview](#file-names-and-preview)
- [Progress and cancellation](#progress-and-cancellation)
- [Settings](#settings), [updates](#updates) and [save history](#save-history)
- [Save errors and crash reports](#save-errors-and-crash-reports)

## Installation

Run the Windows x64 WinUI installer from [GitHub Releases][releases].
Follow the prompts for dependencies.
See [installation and requirements][install].

Start the editor without administrator rights so you can drag files from
Explorer. If you have trouble opening a file, see [known limitations][faq].

## FFmpeg

The installer leaves FFmpeg out. If Clip Chopper cannot find a compatible
build, it opens **Set up FFmpeg**.

- **Choose folder** opens a local copy. Select the `bin` folder of a shared
  build you trust.
- **Download and install** gets Gyan's latest stable Windows x64 shared
  build from GitHub by default.
- **Download manually** opens the releases page. From the `full_build-shared`
  ZIP, copy the contents of `bin` to the path on screen. Select **Retry**.

The app checks the download size, SHA-256 and DLLs before installation.
It leaves existing files alone and does not update FFmpeg in the background.
If the latest build is incompatible, try the tested version on screen.
See [how to select an FFmpeg release][ffmpeg-release].

## Upgrades

Setup asks before removing an earlier version. You can cancel here.
If removal fails, uninstall Clip Chopper in Windows and run setup again.
See [licenses and silent setup][licenses] for unattended installations.

### Keep your preferences from 2.2

Version 2.3 reads preferences from groups inside `UserSettings` in
`%LOCALAPPDATA%\ClipChopper\settings.json`. It ignores old keys directly
under `UserSettings`. To keep your choices, close the app and run the
[converter][converter] from the repository root with PowerShell 7.4 or later.

```powershell
$folder = Join-Path $env:LOCALAPPDATA 'ClipChopper'
pwsh -NoProfile -File .\ClipChopper\Scripts\Convert-UserSettings.ps1 `
    -Path "$folder\settings.json" -Destination "$folder\converted.json"
```

The script writes a new file. Review `converted.json`. Rename the original
file to keep a backup, then rename the new file to `settings.json`.
If a key contains a colon or two values conflict, the script stops.
Move the old preferences into [Files, Editor or Saving][keys] by hand.
Leave other sections in place.

The converter keeps an explicit video profile. If you saved only **Output**
choices in 2.2, it also preserves your request for a compressed MP4.
It removes the **Finished trim** source choice. Both files use the original
recording and your marks.

### Import settings from 1.5 or 2.0

To import your previous folder and sort order, close the app. From the
repository root, run the [import script][import] with PowerShell 7.4 or later.

```powershell
pwsh -NoProfile -File .\ClipChopper\Scripts\Copy-RegistrySettings.ps1
```

The script adds only missing values to `UserSettings.Files`. It leaves existing
values and the registry unchanged.

## Saving

Choose **Open Folder** and select a recording. Press `I` and `O` to set the
start and end at the current position. For exact times, select the clock
beside the mark buttons.

| Field | Example | Result |
| --- | --- | --- |
| Start | `1:05.5` | 1 minute and 5.5 seconds into the recording |
| End or +seconds | `+1:10` | 70 seconds after Start, here `2:15.5` |
| End or +seconds | `1:02:30` | 1 hour, 2 minutes and 30 seconds from the start |

Review the end time as you type. Select **Apply** to set both marks.
An invalid range leaves both marks unchanged.

Select **Save** or press `Ctrl+S` in the editor to use Quick Save.
The editor uses the saved profile even with Advanced Save open.
Open the menu beside Save to choose **Save as** or **Advanced Save**.

| Action | Result |
| --- | --- |
| Save as | Pick a path once. With Advanced Save open, it uses that draft. |
| Save in Advanced Save | Export once with the choices in that window. |
| Save as default | In Advanced Save, update Quick Save without exporting. |

Closing Advanced Save or selecting **Cancel** discards unsaved changes.
Your marks, crop area, edited file names, individual track numbers and size
limit stay out of the saved profile.

## Advanced Save

A trim normally copies the original streams. The main file uses your video
and audio choices. To save both files, open **Advanced Save**.

1. On **Video**, select **Re-encode** and choose an encoder and preset.
   **Bitrate** lets you type a height, frame rate and bitrate or pick values
   from the lists. **Source** uses the recording's value.
2. On **Audio**, choose the [tracks](#audio-tracks) for the main file.
3. On **Output**, select **Also save a trim** and choose each file type.
   The extra trim keeps every source audio track.
4. Review both files in **Preview**. Select **Save 2 files**.

Clear **Also save a trim** to keep only the main file. With video and audio
set to **Keep as is**, you get one trim. If both files have the same streams
and format, **Save trim** avoids a duplicate.

### File types

| Container | Video encoders for the main file | Mixed audio |
| --- | --- | --- |
| MP4 or MKV | H.264, H.265 / HEVC, VP9 or AV1 | AAC |
| MOV | H.264 or H.265 / HEVC | AAC |
| WebM | VP9 or AV1 | Opus |

Copied tracks must fit the container too. For example, WebM cannot copy
H.264 video or AAC audio. Choose another container, or use VP9 and mix the
audio to Opus. If the file type is incompatible, Advanced Save stays open
so you can correct it. See [container rules][formats] for individual codecs.

The Video tab lists unavailable encoders. Choose a compatible alternative
or select **Re-check encoders** after a driver change.

## Target size

1. On **Video**, select **Re-encode** or **Crop with custom settings**.
2. Change **Bitrate** to **Target size**. Enter a positive size in MB.
   One MB is 1,000,000 bytes. You can use a decimal point or comma.
3. Review the video bitrate beside the size field. If the audio leaves too
   little room, enter at least the minimum shown or remove the audio.
   If a track's bitrate is unknown, mix the tracks or exclude that track.
4. Open **Preview** to see the estimate for each file. Save the clip.

Only the main file has a limit. Clip Chopper keeps the frame rate and the
dimensions after any crop. It reserves space for the audio and container.
For a silent 150-second MP4 with a 20 MB limit, the initial video bitrate
is 1045 kbit/s.

If the file exceeds the limit, the app can retry twice at lower bitrates.
If no attempt fits, it keeps the smallest valid file and shows its actual
size and the limit. The trim stays separate.

**Save as default** is unavailable in this mode. Switch back to **Bitrate**
to restore your manual values.

## Audio tracks

To remove a microphone track without encoding the video again, turn off
Crop and choose **Keep as is** on **Video**. On **Audio**, choose
**Keep only selected tracks** and clear the microphone track.

| Audio choice | Main file |
| --- | --- |
| Keep as is | Copies every audio track. |
| Mix selected tracks into one | Creates one AAC or Opus track. |
| Keep only selected tracks | Copies the selected tracks separately. |

A new window or recording starts with all tracks selected. **Keep as is**
hides the list. Switching back restores the selection for this recording.
Clear all tracks for silence.

**Save as default** stores the mode without track numbers. In mix mode,
Quick Save mixes all tracks. In selected tracks mode, it saves a silent
main file.
Listen before sharing. An extra trim still includes the microphone.

## Crop

Choose **Crop** in the editor and drag over the area to keep. Crop applies
once to each requested file before scaling. Crop alone creates no extra file.
The edges move inward to whole 2 × 2 pixel blocks. Review the dimensions in
**Output** or **Preview**.

A cropped trim uses H.264 (NVIDIA) and needs OpenCL. For a main file alone,
choose **Crop with custom settings** and a compatible encoder. On **Output**,
clear **Also save a trim**. Cropping BT.2020 video also needs OpenCL for
color conversion. Turn off Crop to restore the original video choice.

## File names and preview

On **Output**, edit each name without its extension. Use the reset button
beside a name to return to the template. Choosing another recording resets
these edits.

Choose the source folder, Videos, Desktop, a recent folder or **Browse**.
**Source folder / Clips** and **Videos / Clips** create a subfolder on save.
Recent folders last until you close the editor or reset preferences.
If a folder is missing, choose another one.

- On **Preview**, inspect the marks, duration, destination and final names.
  Each card lists the container, video settings, source audio tracks and
  estimated size. An estimate can exclude audio with an unknown bitrate.
- Copied video can start at the preceding keyframe. For a main file that
  starts at the marked frame, use **Re-encode**.
- After changing the marks, select **Refresh**. Expand **FFmpeg options**
  to see the commands and temporary paths. Preview writes no video or history.
- With two files, **Save as** sets the trim path. The app saves the main
  file in the same folder with its own name. For a single file, the picker
  sets its name, folder and type.

### Name templates

Open **More > Settings > Saving**. Edit the templates without extensions.
Review the examples and select **Save names**. A name you edited in Advanced
Save keeps your edit until you reset it or change the recording.

| Template | Example result |
| --- | --- |
| `Trimmed <FILENAME>` | `Trimmed game.mkv` |
| `Converted_<START:HHmm_dd_MM_yyyy>` | `Converted_2116_17_12_2026.mp4` |

`<FILENAME>` omits the last extension. `<START:format>` uses the recording time
in a ShadowPlay or OBS name. For example, `Replay 2026-12-17 21-16-18.mkv`
gives `2116` for `<START:HHmm>`. If the name has no timestamp, the app uses the
file creation time and shows a note in Preview. Avoid colons and slashes in
the date format.

If Save finds a name in use, it adds a number. Under **If taken**, choose
`name (1)` or `name_1`. For example, `Trimmed game.mp4` becomes
`Trimmed game (1).mp4` with the default suffix.

## Progress and cancellation

The status bar names the active file and any finished trim. A size retry
shows **Retry 1 of 2** or **Retry 2 of 2**. The editor estimates the time
left once it has enough samples. Each stage and retry gets a new estimate.
If the estimate expires, the editor reports a delay.

Select **Cancel** beside the progress bar to stop the export. Wait for
**Cancelling** to clear. If the trim is ready, the app keeps it and shows
its name. A failure during the main export also leaves a finished trim intact.

If you close the editor during export, work continues while you choose
**Finish and close**, **Cancel and close** or **Stay**. Escape keeps the
editor open. After **Finish and close**, use **Stay open** in the status bar
to change your mind. If the export finishes first, the dialog lists the files
and disables cancellation. An error or history warning keeps the editor open.

## Settings

Open **More > Settings**.

| Page | What you can change |
| --- | --- |
| General | Set the files pane width for the next launch or reset preferences. |
| Playback | Set startup volume and choose **Auto** or **Always** for seeking. |
| Appearance | Choose **System**, **Light** or **Dark**. Toggle **Mica Alt**. |
| Saving | Review Quick Save, edit name templates and turn on save history. |
| About | See the installed version and choose how to look for updates. |

**Auto** seeks precisely on short clips. On longer recordings, hold Shift
for precise seeking. **Mica Alt** adds a stronger desktop tint where Windows
allows transparency.

To start over, select **General > Reset to defaults > Reset all**.
This closes Advanced Save and restores one trim beside the source, the
default names and the System theme. It turns off Mica Alt, daily update
requests and save history. It keeps your videos, marks and existing history.

## Updates

Go to **More > Settings > About** and select **Check for updates**.
**Stable** is the default channel. Choose **Pre-release** to include previews
along with stable releases. **View release** opens GitHub. You decide
whether to download and install the release.

**Check GitHub daily** enables automatic checks while the app runs.
Preview builds use automatic checks only on **Pre-release**. Select the
version in the editor title bar to open **About**. **Dismiss** clears the
result and hides the notice. Automatic checks show a new version once.
A manual check can show it again.

GitHub receives the app name and your IP address. The request sends no
recording details. The app stores update information in `updates.json` beside
`settings.json`. With compatible FFmpeg installed, editing and saving also
work offline.

## Save history

History is off by default. To enable it, turn on **Save export history**
under **More > Settings > Saving**. Each finished file adds one JSON line
to `%LOCALAPPDATA%\ClipChopper\ClipChopper.saves.jsonl` beside `settings.json`.
The app leaves the 2.2 history files in their output folders.

Each entry records the full source and output paths, the marks and the UTC
save time. `Kind` is `trim` or `share`. If you cancel the second file, the trim
keeps its entry. If the app cannot append a record, it keeps the video and
shows a warning. Make sure the file is writable and the last line is complete.
To start a new history, rename the old file. The app does not add missed
entries later.

## Save errors and crash reports

For an export failure, open **View Log** in the error dialog. An FFmpeg
failure includes its exit code. This text can include paths and commands.

The local operation log works independently of save history. Open
`%LOCALAPPDATA%\ClipChopper\logs` and sort `operations*.log` by date.
Look for the UTC time and the same `save` value. For example, `Trim succeeded`
followed by `ShareCopy failed` means that the trim is safe.
The app starts a new log at about 1 MiB and removes older logs.
It omits file names, paths, commands and error text. A log failure does not
block export.

For an unhandled exception, the app tries to append a report to
`%LOCALAPPDATA%\ClipChopper\crash.log`. Review diagnostic files for private
details before sharing an excerpt.

[releases]: https://github.com/StableForge/clip-chopper/releases
[install]: https://github.com/StableForge/clip-chopper/wiki/Installation-and-requirements
[faq]: https://github.com/StableForge/clip-chopper/wiki/Known-limitations-and-FAQ
[ffmpeg-release]: ../ClipChopper/Libraries/ClipChopper.Configuration/README.md#change-a-setting
[licenses]: Clip%20Chopper%20-%20Build%20and%20Test.md#licenses
[converter]: ../ClipChopper/Scripts/Convert-UserSettings.ps1
[keys]: ../ClipChopper/Libraries/ClipChopper.Configuration/README.md
[import]: ../ClipChopper/Scripts/Copy-RegistrySettings.ps1
[formats]: ../ClipChopper/Libraries/ClipChopper.Domain/Media/ContainerRules.cs
