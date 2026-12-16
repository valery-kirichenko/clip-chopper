#Requires -Version 7.4
# Run with pwsh. The registry calls below use a local test fixture.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot '..\..\Scripts\Copy-RegistrySettings.ps1'
$original = $env:LOCALAPPDATA
$folder = [IO.Directory]::CreateTempSubdirectory('ClipChopper-Migration-')
$build = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\..\Directory.Build.props') -Raw)).Project.PropertyGroup
$path = Join-Path $folder.FullName $build.Product $build.SettingsFileName

function Get-ItemProperty([string] $LiteralPath) {
    if ($LiteralPath -ne 'HKCU:\Software\ClipChopper') { throw "Unexpected registry path $LiteralPath" }
    if ($null -eq $values) { throw [System.Management.Automation.ItemNotFoundException]::new() }
    return $values
}

try {
    $env:LOCALAPPDATA = $folder.FullName
    $values = $null
    if ((& $scriptPath) -notmatch 'No settings found' -or [IO.File]::Exists($path)) { throw 'Missing key' }

    $values = [pscustomobject]@{ PreviousPath = 'C:\Videos'; SortKind = 'Descending' }
    $messages = & $scriptPath 6>&1
    if (($messages -join ' ') -notmatch 'No text value for SortAttribute') {
        throw 'Missing sort attribute'
    }
    $first = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($first.User.PreviousPath -ne $values.PreviousPath -or $first.User.SortKind -ne 'Descending' -or
        $first.User.PSObject.Properties['SortAttribute']) { throw 'First import' }

    $existing = '{"user":{"previouspath":"D:\\Clips","OutputExtension":".mov"},"FFmpeg":{"TestedVersion":"9.1"},"Other":[1,2]}'
    [IO.File]::WriteAllText($path, $existing)
    $values = [pscustomobject]@{ PreviousPath = 'C:\Videos'; SortKind = 'Ascending'; SortAttribute = 'Date' }
    & $scriptPath
    $content = [IO.File]::ReadAllText($path)
    $saved = $content | ConvertFrom-Json
    if ($saved.User.PreviousPath -ne 'D:\Clips' -or $saved.User.OutputExtension -ne '.mov' -or
        $saved.User.SortKind -ne 'Ascending' -or $saved.User.SortAttribute -ne 'Date' -or
        $saved.FFmpeg.TestedVersion -ne '9.1' -or ($saved.Other -join ',') -ne '1,2') { throw 'Existing values' }

    & $scriptPath
    if ([IO.File]::ReadAllText($path) -cne $content) { throw 'Repeated import changed the file' }

    [IO.File]::WriteAllText($path, '{"User":null,"User:SortKind":"Descending"}')
    & $scriptPath
    $saved = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    if ($saved.User.SortKind -or $saved.'User:SortKind' -ne 'Descending' -or
        $saved.User.SortAttribute -ne 'Date') { throw 'Flat key or empty section' }

    foreach ($invalid in '{', '[]', '{"User":false}', '{"User":{"SortKind":"A","sortkind":"B"}}') {
        [IO.File]::WriteAllText($path, $invalid)
        $failed = $false
        try { & $scriptPath } catch { $failed = $true }
        if (!$failed -or [IO.File]::ReadAllText($path) -cne $invalid) { throw 'Invalid file' }
    }
    Write-Output 'Registry migration tests passed.'
} finally {
    $env:LOCALAPPDATA = $original
    $folder.Delete($true)
}
