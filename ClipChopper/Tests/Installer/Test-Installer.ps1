# Run after publishing the app and compiling Setup.iss. This test never runs the installer.
[CmdletBinding()]
param(
    [string] $ExpectedVersion
)

$ErrorActionPreference = 'Stop'
$build = ([xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\..\Directory.Build.props') -Raw)).Project.PropertyGroup
$product = $build.Product
$installer = Join-Path $PSScriptRoot '..\..\Applications\ClipChopper.WinUIApp\Installer'
$publish = Join-Path $installer 'publish'

foreach ($name in $build.SettingsFileName, 'ffmpeg.json', 'config.json') {
    if (Test-Path -LiteralPath (Join-Path $publish $name)) {
        throw "The installer must not ship $name."
    }
}
foreach ($name in "$product.exe", "$product.deps.json", 'Microsoft.WindowsAppRuntime.Bootstrap.dll', 'libmediainfo.dll', 'Assets\icon.ico', 'ClipChopper.Configuration.dll', 'LICENSE') {
    if (-not (Test-Path -LiteralPath (Join-Path $publish $name) -PathType Leaf)) {
        throw "Missing $name in the Windows x64 publish folder."
    }
}
if (Test-Path -LiteralPath (Join-Path $publish 'runtimes')) {
    throw 'The Windows x64 publish must put native files in the root.'
}

$manifest = Get-Content -LiteralPath (Join-Path $publish "$product.deps.json") -Raw | ConvertFrom-Json
if ($manifest.runtimeTarget.name -notlike '*/win-x64') {
    throw 'The published app must target win-x64.'
}

$app = (Get-Item -LiteralPath (Join-Path $publish "$product.exe")).VersionInfo
$version = $app.ProductVersion.Split('+')[0]
if ($ExpectedVersion -and $version -cne $ExpectedVersion) {
    throw "Expected $ExpectedVersion but the app reports $version."
}

$output = Join-Path $installer "bin\$product-$version"
$file = "$output.exe"
if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
    throw "Compile Setup.iss for version $version first."
}
$setup = (Get-Item -LiteralPath $file).VersionInfo
if ($setup.ProductVersion.TrimEnd() -cne $version -or $setup.FileVersion.TrimEnd() -ne $app.FileVersion) {
    throw "Version mismatch between the app and $file."
}

$packed = @{}
foreach ($entry in (Import-Csv -LiteralPath "$output.manifest.txt" -Delimiter "`t")) {
    $name = [IO.Path]::GetFileName($entry.SourceFilename)
    if ($name -match '^(ff(mpeg|probe|play)\.exe|(av(codec|device|format|filter|util)|sw(resample|scale)|postproc)-\d+\.dll)$') {
        throw "The installer must not include $name."
    }
    $packed[$entry.SourceFilename] = $entry.SHA256Sum
}
foreach ($item in (Get-ChildItem -LiteralPath $publish -File -Recurse)) {
    $hash = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
    if ($packed[$item.FullName] -ne $hash) {
        throw "The installer is missing the current copy of $($item.FullName)."
    }
}

Write-Output "Installer and app match at $version. All published files match the installer manifest."
