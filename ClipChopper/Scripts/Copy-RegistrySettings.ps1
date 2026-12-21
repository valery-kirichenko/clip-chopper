#Requires -Version 7.4
<#
.SYNOPSIS
Copies the last folder and sort order from the old registry key to UserSettings.Files.
.EXAMPLE
Close Clip Chopper. From the repository root, run:
pwsh -NoProfile -File .\ClipChopper\Scripts\Copy-RegistrySettings.ps1
The script keeps existing settings and leaves the registry unchanged.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$key = 'HKCU:\Software\ClipChopper'
try {
    $old = Get-ItemProperty -LiteralPath $key
} catch [System.Management.Automation.ItemNotFoundException] {
    Write-Output "No settings found at $key."
    return
}

$build = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Directory.Build.props') -Raw)).Project.PropertyGroup
$directory = Join-Path $env:LOCALAPPDATA $build.Product
$path = Join-Path $directory $build.SettingsFileName
$options = [System.Text.Json.Nodes.JsonNodeOptions]@{ PropertyNameCaseInsensitive = $true }
$documentOptions = [System.Text.Json.JsonDocumentOptions]@{ AllowTrailingCommas = $true; CommentHandling = 'Skip' }
$root = [System.Text.Json.Nodes.JsonObject]::new($options)
if (Test-Path -LiteralPath $path) {
    $root = [System.Text.Json.Nodes.JsonNode]::Parse([IO.File]::ReadAllText($path), $options, $documentOptions)
    if ($root -isnot [System.Text.Json.Nodes.JsonObject]) { throw "Expected a JSON object in $path." }
} else {
    $root['FFmpegSettings'] = [System.Text.Json.Nodes.JsonObject]::new($options)
}
$section = 'UserSettings'
if ($null -eq $root[$section]) { $root[$section] = [System.Text.Json.Nodes.JsonObject]::new($options) }
$user = $root[$section]
if ($user -isnot [System.Text.Json.Nodes.JsonObject]) { throw "Expected an object for $section in $path." }
$filesSection = "${section}:Files"
$flatFiles = $root[$filesSection]
if ($null -ne $flatFiles -and $flatFiles -isnot [System.Text.Json.Nodes.JsonObject]) {
    throw "Expected an object for $filesSection in $path."
}
if ($null -eq $user['Files']) { $user['Files'] = [System.Text.Json.Nodes.JsonObject]::new($options) }
$files = $user['Files']
if ($files -isnot [System.Text.Json.Nodes.JsonObject]) { throw "Expected an object for $section.Files in $path." }

$copied = foreach ($name in 'PreviousPath', 'SortAttribute', 'SortKind') {
    if ($old.$name -isnot [string] -or [string]::IsNullOrWhiteSpace($old.$name)) {
        Write-Information "No text value for $name." -InformationAction Continue
    } elseif ($files.ContainsKey($name) -or $user.ContainsKey("Files:$name") -or
              $root.ContainsKey("${filesSection}:$name") -or ($null -ne $flatFiles -and $flatFiles.ContainsKey($name))) {
        Write-Information "Kept $section.Files.$name." -InformationAction Continue
    } else {
        $files[$name] = [System.Text.Json.Nodes.JsonValue]::Create([string]$old.$name)
        $name
    }
}
if (!$copied) { return }

$null = [IO.Directory]::CreateDirectory($directory)
$temp = Join-Path $directory ([IO.Path]::GetRandomFileName())
try {
    $json = $root.ToJsonString([System.Text.Json.JsonSerializerOptions]@{ WriteIndented = $true })
    [IO.File]::WriteAllText($temp, $json)
    [IO.File]::Move($temp, $path, $true)
} finally {
    [IO.File]::Delete($temp)
}
Write-Output "Copied $($copied -join ', ') to $path."
