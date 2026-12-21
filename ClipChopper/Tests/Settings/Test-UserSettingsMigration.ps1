#Requires -Version 7.4
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot '..\..\Scripts\Convert-UserSettings.ps1'
$folder = [IO.Directory]::CreateTempSubdirectory('ClipChopper-UserSettings-')
$source = Join-Path $folder.FullName 'settings.json'
$target = Join-Path $folder.FullName 'converted.json'

function Assert-ConversionRejected([string] $InputFile, [string] $OutputFile, [string] $Reason) {
    $before = [IO.File]::ReadAllText($InputFile)
    $exists = [IO.File]::Exists($OutputFile)
    if ($exists) { $previous = [IO.File]::ReadAllText($OutputFile) }
    $failed = $false
    try { & $scriptPath -Path $InputFile -Destination $OutputFile } catch {
        if ($_.Exception.Message -notlike $Reason) { throw }
        $failed = $true
    }
    if (!$failed -or [IO.File]::ReadAllText($InputFile) -cne $before) { throw 'Expected a refusal with the original intact.' }
    if ($exists -ne [IO.File]::Exists($OutputFile) -or ($exists -and [IO.File]::ReadAllText($OutputFile) -cne $previous)) {
        throw 'A rejected conversion changed the destination.'
    }
}

try {
    $original = @'
{
    "usersettings": {
        "previouspath": "D:\\Видео", "SortAttribute": "Date", "SortKind": "Descending",
        "FilesPaneWidth": 320, "PreciseSeeking": "Always", "StartupVolume": 0,
        "OutputExtension": ".mov", "OutputFolder": null, "SaveHistoryEnabled": false,
        "fIlEs": { "sortkind": "Descending", "Extra": 21 },
        "Unknown": [true, { "id": 13 }]
    },
    "VideoSettings": { "Reencode": true },
    "FFmpegSettings": { "TestedVersion": "9.1" }
}
'@
    [IO.File]::WriteAllText($source, $original)
    & $scriptPath -Path $source -Destination $target
    if ([IO.File]::ReadAllText($source) -cne $original) { throw 'The source changed.' }
    $converted = Get-Content -LiteralPath $target -Raw | ConvertFrom-Json
    $user = $converted.UserSettings
    if ($user.Files.PreviousPath -cne 'D:\Видео' -or $user.Files.SortAttribute -cne 'Date' -or
        $user.Files.SortKind -cne 'Descending' -or $user.Files.Extra -ne 21) { throw 'Files settings' }
    if ($user.Editor.FilesPaneWidth -ne 320 -or $user.Editor.PreciseSeeking -cne 'Always' -or
        $user.Editor.StartupVolume -ne 0) { throw 'Editor settings' }
    if ($user.Saving.OutputExtension -cne '.mov' -or !$user.Saving.PSObject.Properties['OutputFolder'] -or
        $null -ne $user.Saving.OutputFolder -or $user.Saving.SaveHistoryEnabled -isnot [bool] -or
        $user.Saving.SaveHistoryEnabled) { throw 'Saving settings' }
    if ($user.Unknown[1].id -ne 13 -or !$user.Unknown[0] -or !$converted.VideoSettings.Reencode -or
        $converted.FFmpegSettings.TestedVersion -cne '9.1') { throw 'Unrelated settings changed.' }
    if ($user.PSObject.Properties.Name.Count -ne 4) { throw 'A flat value remains.' }

    Assert-ConversionRejected $source $target 'Choose a destination*'
    Assert-ConversionRejected $source $source 'Choose a destination*'
    $again = Join-Path $folder.FullName 'again.json'
    & $scriptPath -Path $target -Destination $again
    if ([IO.File]::ReadAllText($again) -cne [IO.File]::ReadAllText($target)) { throw 'Repeated conversion changed the result.' }

    $unused = Join-Path $folder.FullName 'unused.json'
    $cases = @{
        '{' = 'Invalid settings JSON.'
        '[]' = 'Expected a JSON object*'
        '{"UserSettings":false}' = 'Expected an object for UserSettings.'
        '{"UserSettings":{"Files":[]}}' = 'Expected an object for UserSettings.Files.'
        '{"UserSettings":{"SortKind":"Name","sortkind":"Date"}}' = 'Duplicate settings keys*'
        '{"UserSettings":{"Saving":{"outputfolder":null},"OutputFolder":"C:\\Videos"}}' = 'Conflicting values*'
        '{"UserSettings":{"StartupVolume":[]}}' = 'Expected a scalar for UserSettings.StartupVolume.'
        '{"UserSettings":{"Editor":{"StartupVolume":{}}}}' = 'Expected a scalar for UserSettings.Editor.StartupVolume.'
        '{"UserSettings:SortKind":"Ascending"}' = 'Move keys with colons*'
        '{"UserSettings":{"Files:SortKind":"Descending"}}' = 'Move keys with colons*'
        '{"Other":[{"x":1,"X":2}]}' = 'Duplicate settings keys*'
    }
    foreach ($case in $cases.GetEnumerator()) {
        [IO.File]::WriteAllText($source, $case.Key)
        Assert-ConversionRejected $source $unused $case.Value
    }
    if ($folder.GetFileSystemInfos().Count -ne 3) { throw 'Unexpected files after conversion.' }
    foreach ($separate in $true, $false) {
        $profile = @{ ShareSettings = @{ SeparateFile = $separate; UseTrimmedFile = $separate; Extra = 17 } }
        $json = ConvertTo-Json $profile
        [IO.File]::WriteAllText($source, $json)
        $output = Join-Path $folder.FullName "output-$separate.json"
        & $scriptPath -Path $source -Destination $output
        $converted = Get-Content -LiteralPath $output -Raw | ConvertFrom-Json
        if ($converted.VideoSettings.Reencode -ne $true -or $converted.ShareSettings.SeparateFile -ne $separate) {
            throw 'Lost the MP4 choice from the 2.2 Output page.'
        }
        if ($converted.ShareSettings.PSObject.Properties['UseTrimmedFile'] -or $converted.ShareSettings.Extra -ne 17) {
            throw 'Expected only the obsolete source flag to disappear.'
        }
        if ([IO.File]::ReadAllText($source) -cne $json) { throw 'The source changed.' }
    }

    [IO.File]::WriteAllText($source, '{"ShareSettings":{"SeparateFile":true,"UseTrimmedFile":false},"VideoSettings":{"Reencode":false}}')
    & $scriptPath -Path $source -Destination $unused
    $converted = Get-Content -LiteralPath $unused -Raw | ConvertFrom-Json
    if ($converted.VideoSettings.Reencode -ne $false -or $converted.ShareSettings.PSObject.Properties['UseTrimmedFile']) {
        throw 'An explicit video choice must take precedence.'
    }
    [IO.File]::WriteAllText($source, '{"ShareSettings":{"SeparateFile":true}}')
    $partial = Join-Path $folder.FullName 'partial.json'
    & $scriptPath -Path $source -Destination $partial
    if ((Get-Content -LiteralPath $partial -Raw | ConvertFrom-Json).VideoSettings) {
        throw 'A single output flag must not enable compression.'
    }
    Write-Output 'User settings migration tests passed.'
} finally {
    $folder.Delete($true)
}
