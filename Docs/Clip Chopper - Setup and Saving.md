# Clip Chopper - Setup and Saving

- [Installation](#installation)
- [FFmpeg](#ffmpeg)
- [Upgrades](#upgrades)
- [Saving](#saving)
- [Save errors and crash reports](#save-errors-and-crash-reports)

## Installation

Open [GitHub Releases][releases]. Choose the numbered WinUI installer for Windows x64.
Run the installer and follow the prompts for dependencies. See [installation and requirements](https://github.com/valery-kirichenko/clip-chopper/wiki/Installation-and-requirements).

Start the editor without administrator rights so you can drag files from Explorer.
If you have trouble opening a file, see [known limitations and FAQ](https://github.com/valery-kirichenko/clip-chopper/wiki/Known-limitations-and-FAQ).

## FFmpeg

From version 2.1, the installer leaves FFmpeg out. If Clip Chopper cannot find a compatible build, it opens **Set up FFmpeg**.

| Goal | What to do |
| --- | --- |
| Use a local copy | Select **Choose folder** and open the `bin` folder of a shared build you trust. |
| Let the app install FFmpeg | Select **Download and install**. By default, the app downloads Gyan's latest stable Windows x64 shared build from GitHub. |
| Install from a ZIP | Select **Download manually** to open the releases page. From the `full_build-shared` ZIP, copy the contents of `bin` to the path on screen. Select **Retry**. |

The app checks the download size, SHA-256 and DLLs before installation. It leaves existing files alone and does not update FFmpeg in the background.
If the latest build is incompatible, try the tested version on screen. See [how to select an FFmpeg release](../ClipChopper/Libraries/ClipChopper.Configuration/README.md#change-a-setting).

## Upgrades

Before removing an earlier installation, setup asks for permission. You can cancel at that point.
If removal fails, open the list of installed apps in Windows. If Clip Chopper still appears there, uninstall it. Run setup again.
See [licenses and silent setup](Clip%20Chopper%20-%20Build%20and%20Test.md#licenses) for unattended installations.

### User preferences in 2.3

Version 2.3 groups preferences under `UserSettings` in the same `settings.json` file.
The editor ignores old keys directly under `UserSettings`. To keep your choices, close the app and run the [converter](../ClipChopper/Scripts/Convert-UserSettings.ps1) from the repository root with PowerShell 7.4 or later.

```powershell
$folder = Join-Path $env:LOCALAPPDATA 'ClipChopper'
pwsh -NoProfile -File .\ClipChopper\Scripts\Convert-UserSettings.ps1 -Path "$folder\settings.json" -Destination "$folder\converted.json"
```

The script writes a new file. Review it, rename the original to keep a backup and rename the new file to `settings.json`.
If any key contains a colon or two values conflict, the script stops. Move only the old user preferences into [Files, Editor or Saving](../ClipChopper/Libraries/ClipChopper.Configuration/README.md) by hand.
Leave other sections in place.

If you changed only **Output** in 2.2, run the converter to keep your MP4 choice.
The converter preserves an explicit video profile and removes the **Finished trim** source choice.
Without an explicit **Re-encode** setting, the app saves one trim.

### Appearance

Open **More > Settings > Appearance**. **System** follows Windows. **Light** or **Dark** changes the app immediately.
Use **Mica Alt** for a stronger desktop tint on supported systems. With transparency off, Windows can show a solid background.
**Reset to defaults** in General restores System and turns Mica Alt off.

### Check for updates

Open **More > Settings > About** and select **Check for updates**. **View release** opens the GitHub page of a newer version.
**Stable** is the default. Choose **Pre-release** to include previews. This channel also offers newer stable versions.
You choose whether to download and install it.

Turn on **Check GitHub daily** for automatic checks while the app is open. Preview builds check automatically only on **Pre-release**.
Select the version in the editor title bar to open **About**. **Dismiss** hides the notice and clears the result.
Automatic checks show each new version once. A manual check can show it again.
The check sends GitHub the app name and exposes your IP address. It sends no recording details.
The app keeps the last check and release information in `updates.json` beside `settings.json`.
Turn the option off or reset preferences to stop automatic checks. You can still check manually.

### Import settings from 1.5 or 2.0

From version 2.1, Clip Chopper stores [your preferences](https://github.com/valery-kirichenko/clip-chopper/wiki/Settings) in `%LOCALAPPDATA%\ClipChopper\settings.json`.
To import your previous folder and sort order, close the app. From the repository root, run the [import script](../ClipChopper/Scripts/Copy-RegistrySettings.ps1) once with PowerShell 7.4 or later.

```powershell
pwsh -NoProfile -File .\ClipChopper\Scripts\Copy-RegistrySettings.ps1
```

The script copies only missing values into `UserSettings.Files`. It leaves existing values and the registry unchanged.

## Saving

[Mark the start and end](https://github.com/valery-kirichenko/clip-chopper/wiki/Using-the-app) of one clip.

### Choose what to keep in version 2.3

On a clean installation or after **Reset to defaults**, **Save** and `Ctrl+S` write one trim beside the source.
Without Crop, the app copies the video and all audio tracks in the source container. It needs no video encoder.
Crop changes the picture and requires an encoder. It does not add a file.

The editor uses your Quick Save profile for **Save** and `Ctrl+S`.
Open **More > Settings > Saving** to see the profile. Select **Advanced Save** to edit a copy.

- Use **Preview** to inspect this export. Select **Save** in Advanced Save to export once.
- Select **Save as default** to keep the profile for future clips without starting an export.
  Clip marks, crop coordinates and individual track numbers stay out of the profile.
- Select **Cancel** or close the window to discard changes since the last **Save as default**.
- With Advanced Save open, **Save as** in the editor uses that window's choices. The picked name and path apply to one export.

### Set clip times from version 2.2

Press `I` to mark the start at the current position. Press `O` to mark the end.
For exact times, select the clock next to the Start and End buttons.
Enter minutes and seconds (`1:05` or `01:05.5`) or hours, minutes and seconds (`1:02:30`).
For End, you can also enter a duration from Start. For example, `+45` adds 45 seconds and `+1:10` adds 70 seconds.
From version 2.3, the dialog shows the resulting end time as you type. For recordings of an hour or more, the editor shows hours throughout.
Select **Apply** to set both marks. An invalid range leaves both marks unchanged.

### Save with one action from version 2.2

Select **Save** or press `Ctrl+S` to write the clip to the saved folder without a dialog. By default, the clip goes beside the source.
For example, `game.mp4` produces `Trimmed game.mp4`. If that name exists, the next trim is `Trimmed game (1).mp4`.

The status bar below the controls shows the selected range. During a save it shows the current step.
If you also save a compressed MP4, the percentage starts over for that file.
Once FFmpeg reports enough progress, the editor estimates the time left in that step.
If the estimate expires, the editor reports the delay instead of counting down to zero.

Select **Cancel** beside the progress bar to stop the current export and keep the editor open.
Wait for **Cancelling** to clear before you save again. If the trim is ready, the status bar names the file that the editor kept.

- In **Advanced Save → Output**, choose the source folder, Videos, Desktop or a recent folder. Use **Browse** for another folder.
  Recent folders last until you close the editor or reset preferences.
- Choose **Source folder / Clips** or **Videos / Clips** to use a subfolder. **Preview** shows the path. Only **Save** creates the subfolder.
  If a recent folder is missing, choose another folder.
- Select **Save as default** to reuse your choice with Quick Save. **Source folder** follows each recording.
- To choose a name, folder or file type for one clip, open the menu next to Save and select **Save as**.
  In earlier versions, **Save** opens this dialog.

If you close the editor during export, the export continues while you decide.
Select **Finish and close**, **Cancel and close** or **Stay**. Escape keeps the editor open.
After **Finish and close**, select **Stay open** in the status bar to keep editing while the export continues.
If you close a minimized editor during export, the editor returns to show the question.
If the export finishes first, the dialog shows the saved files and disables cancellation.
An error or a save history warning keeps the editor open.

### File names and preview from version 2.2

Open **More > Settings > Saving** to edit the file name templates. Leave off the extension. Save adds it for the selected file type.
Review the examples and select **Save names**. The new names also apply to an open Advanced Save window.

| Template | Example result |
| --- | --- |
| `Trimmed <FILENAME>` | `Trimmed game.mkv` |
| `Converted_<START:HHmm_dd_MM_yyyy>` | `Converted_2116_17_12_2026.mp4` |

`<FILENAME>` keeps the source name up to its last extension.
`<START:format>` uses the recording time in a ShadowPlay or OBS name. For example, `Replay 2026-12-17 21-16-18.mkv` gives `2116` for `<START:HHmm>`.
If the name has no timestamp, the app uses the file creation time and shows a note in Preview.
Use a date format without colons or slashes. For duplicate names, choose `name (1)` or `name_1`.

Open **Advanced Save → Preview** to see the names, settings and estimated sizes without writing any output.
Select **Show FFmpeg commands** to inspect the temporary paths. A trim can start at an earlier keyframe, so sizes are estimates.
If the source bitrate is unknown, choose a fixed bitrate to see the MP4 command and size.
After a change to the marks, select **Refresh**. Save checks names again in case another file took one.
**Save as** overrides the first path. A separate MP4 still uses its template in the chosen folder.

### Save history

From version 2.3, history is off by default, even after an upgrade. Clip Chopper leaves the history files from version 2.2 in their output folders.
To turn history on, open **More > Settings > Saving** and turn on **Save export history**.
Save and Save as append one JSON line per finished video to `ClipChopper.saves.jsonl` beside `settings.json`.
**Reset to defaults** turns history off and keeps your videos and existing history.
Preview writes nothing. If you cancel compression or it fails, a finished trim keeps its entry.

- `Output` is the full path of the finished file. `Kind` is `trim` or `share`.
- `Source` is the full path of the original recording.
- `Start` and `End` are the selected times in the original recording. A copied clip can start at an earlier keyframe.
- `SavedAtUtc` is the time of the save. `ClipChopper` is the format version.

If the app cannot update the history, it keeps the video and shows a warning. Check the file permissions and format.
To start a new history, move the old file to another name. The app does not add missed entries later.

### Share copies from version 2.2

Version 2.1 saves only the trim. See the [2.2 milestone](https://github.com/valery-kirichenko/clip-chopper/milestone/9) for the scope of this feature.
Check [GitHub Releases][releases] for available installers.

Open **Advanced Save → Video** and select **Re-encode** to make a compressed MP4.
On **Output**, use **Write the compressed file separately** to keep the trim too.

| Choice | Files for a source named `game.mkv` with Save |
| --- | --- |
| Re-encode with **Write the compressed file separately** on | `Trimmed game.mkv` and the MP4 from the compressed file template |
| Re-encode with the checkbox off | Only the MP4 from the compressed file template |
| Keep both video and audio as is | `Trimmed game.mkv` |

The MP4 starts at the marked frame in the original recording. A copied trim can start at an earlier keyframe.
If you save only the MP4, **Save as** accepts an MP4 name only.
With a name collision, Save adds a number instead of replacing a file.

Each file uses the same crop once. The MP4 uses the selected area before scaling.
For BT.2020 video, the app uses OpenCL to convert the colors after the crop and before scaling.

At startup, Clip Chopper asks FFmpeg to encode one frame with each listed video encoder that the app offers.
Check the results under **Advanced Save → Video**. After a driver change, select **Re-check encoders**.
If the required encoder is unavailable, Save names it and stops. Choose another encoder or select **Keep as is**.
A cropped trim requires `h264_nvenc` and OpenCL. For a cropped MP4 without a trim, only the MP4 encoder is required.
BT.2020 conversion still needs OpenCL. To copy video without an encoder, turn off Crop and select **Keep as is**.

### Audio choices from version 2.3

To remove a microphone track without encoding the video again, leave **Video** on **Keep as is**.
On **Audio**, select **Keep only selected tracks** and clear the microphone track.
On **Output**, leave **Also save a trim with all audio** off unless you need a second file with every source track.
Check the tracks and the file count in **Preview**. Copied video can start at an earlier keyframe. Crop still requires a video encoder.

In **Audio**, each new recording or Advanced Save window starts with all tracks checked.
**Mix selected tracks into one** converts the checked tracks to AAC or, for WebM, Opus. **Keep only selected tracks** keeps them separate.
Clear all tracks for silence. **Keep as is** hides the list and copies all audio. Switch back to restore your selection.
**Save as default** keeps the mode without track numbers. Quick Save mixes all tracks in mix mode and saves a silent main file in selected tracks mode.
Listen to the copy before sharing it.

## Save errors and crash reports

From version 2.2, select **View Log** in the error dialog for details. For an FFmpeg failure, the log includes the exit code.
If the share copy fails, the finished trim stays in place. Check the format and encoder before you try again.

After you close the dialog, open `%LOCALAPPDATA%\ClipChopper\logs` in File Explorer.
Sort `operations*.log` by date and open the newest file. The editor starts a new file at about 1 MiB and removes older files.
Look for the UTC time of the error. Lines with the same `save` value describe one save.
If you see `Trim succeeded` and then `ShareCopy failed`, the trim is safe. The second line gives the reason and any error codes.

Share only the lines that explain the problem. Review the times, app version and actions first.
The operation log omits file names, paths, commands and error text. Details in **View Log** can include them.
If the editor cannot write the log, you can still edit and save.

For an unhandled exception, Clip Chopper tries to append a report to `%LOCALAPPDATA%\ClipChopper\crash.log`.
The report can contain local paths. Review it before sharing it.

[releases]: https://github.com/valery-kirichenko/clip-chopper/releases
