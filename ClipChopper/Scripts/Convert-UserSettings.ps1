#Requires -Version 7.4
using namespace System.Text.Json.Nodes

<#
.SYNOPSIS
Copies settings to a new file and groups the flat user preferences from version 2.2.
.EXAMPLE
pwsh -NoProfile -File .\ClipChopper\Scripts\Convert-UserSettings.ps1 -Path .\settings.json -Destination .\new-settings.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Path,
    [Parameter(Mandatory)][string] $Destination
)

$ErrorActionPreference = 'Stop'

function Assert-SettingsKeys([JsonNode] $Node) {
    if ($Node -is [JsonObject]) {
        # Reading every object also exposes duplicate keys to the case-insensitive dictionary.
        foreach ($property in $Node.GetEnumerator()) {
            if ($property.Key.Contains(':')) { throw 'Move keys with colons by hand before conversion.' }
            Assert-SettingsKeys $property.Value
        }
    } elseif ($Node -is [JsonArray]) {
        foreach ($item in $Node) { Assert-SettingsKeys $item }
    }
}

$sourcePath = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($Path)
$targetPath = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($Destination)
if (Test-Path -LiteralPath $targetPath) { throw 'Choose a destination that does not exist.' }

$options = [JsonNodeOptions]@{ PropertyNameCaseInsensitive = $true }
$documentOptions = [System.Text.Json.JsonDocumentOptions]@{ AllowTrailingCommas = $true; CommentHandling = 'Skip' }
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$json = [IO.File]::ReadAllText($sourcePath, $utf8)
try {
    $root = [JsonNode]::Parse($json, $options, $documentOptions)
    if ($root -isnot [JsonObject]) { throw 'Expected a JSON object.' }
    Assert-SettingsKeys $root
} catch [System.Text.Json.JsonException] {
    throw 'Invalid settings JSON.'
} catch [System.ArgumentException] {
    throw 'Duplicate settings keys. Check the spelling and case of each key.'
}

$groups = [ordered]@{
    Files = 'PreviousPath', 'SortAttribute', 'SortKind'
    Editor = 'FilesPaneWidth', 'PreciseSeeking', 'StartupVolume'
    Saving = 'OutputExtension', 'OutputFolder', 'SaveHistoryEnabled'
}
if ($root.ContainsKey('UserSettings')) {
    $user = $root['UserSettings']
    if ($user -isnot [JsonObject]) { throw 'Expected an object for UserSettings.' }
    foreach ($section in $groups.Keys) {
        if ($user.ContainsKey($section) -and $user[$section] -isnot [JsonObject]) {
            throw "Expected an object for UserSettings.$section."
        }
        foreach ($name in $groups[$section]) {
            $group = $user[$section]
            if ($null -ne $group -and $null -ne $group[$name] -and $group[$name] -isnot [JsonValue]) {
                throw "Expected a scalar for UserSettings.$section.$name."
            }
            if (!$user.ContainsKey($name)) { continue }
            if ($null -eq $group) {
                $group = [JsonObject]::new($options)
                $user[$section] = $group
            }
            $value = $user[$name]
            if ($null -ne $value -and $value -isnot [JsonValue]) { throw "Expected a scalar for UserSettings.$name." }
            if ($group.ContainsKey($name) -and ![JsonNode]::DeepEquals($group[$name], $value)) {
                throw "Conflicting values for UserSettings.$section.$name."
            }
            $null = $user.Remove($name)
            if (!$group.ContainsKey($name)) { $group[$name] = $value }
        }
    }
}

$bytes = $utf8.GetBytes($root.ToJsonString([System.Text.Json.JsonSerializerOptions]@{ WriteIndented = $true }))
$temp = [IO.Path]::Combine([IO.Path]::GetDirectoryName($targetPath), [IO.Path]::GetRandomFileName())
$moved = $false
$stream = [IO.File]::Open($temp, [IO.FileMode]::CreateNew)
try {
    try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
    [IO.File]::Move($temp, $targetPath)
    $moved = $true
} finally {
    if (!$moved) {
        try { [IO.File]::Delete($temp) } catch { Write-Warning "Could not remove temporary file $temp." }
    }
}
Write-Output "Wrote $targetPath."
