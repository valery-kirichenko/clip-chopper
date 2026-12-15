# Run after publishing the app and compiling Setup.iss. This test never runs the installer.
[CmdletBinding()]
param(
    [string] $ExpectedVersion
)

$ErrorActionPreference = 'Stop'
$installer = Join-Path $PSScriptRoot '..\..\Applications\ClipChopper.WinUIApp\Installer'
$publish = Join-Path $installer 'publish'

foreach ($name in 'ClipChopper.exe', 'Microsoft.WindowsAppRuntime.Bootstrap.dll', 'libmediainfo.dll', 'Assets\icon.ico') {
    if (-not (Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) {
        throw "Missing $name in the Windows x64 publish folder."
    }
}
if (Test-Path -LiteralPath (Join-Path $publish 'runtimes')) {
    throw 'The Windows x64 publish must put native files in the root.'
}

$manifest = Get-Content -LiteralPath (Join-Path $publish 'ClipChopper.deps.json') -Raw | ConvertFrom-Json
if ($manifest.runtimeTarget.name -notlike '*/win-x64') {
    throw 'The published app must target win-x64.'
}

$app = (Get-Item -LiteralPath (Join-Path $publish 'ClipChopper.exe')).VersionInfo
$version = $app.ProductVersion.Split('+')[0]
if ($ExpectedVersion -and $version -cne $ExpectedVersion) {
    throw "Expected $ExpectedVersion but the app reports $version."
}

$file = Join-Path $installer "bin\ClipChopper-$version.exe"
$setup = (Get-Item -LiteralPath $file).VersionInfo
if ($setup.ProductVersion.TrimEnd() -cne $version -or $setup.FileVersion.TrimEnd() -ne $app.FileVersion) {
    throw "Version mismatch between the app and $file."
}

Write-Output "Installer and app match at $version. The Windows x64 files are present."
