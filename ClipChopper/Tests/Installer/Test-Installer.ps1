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

$termsPath = Join-Path $installer "bin\$($build.MicrosoftTermsFileName)"
if (!(Test-Path -LiteralPath $termsPath -PathType Leaf)) { throw 'Missing Microsoft terms for the setup wizard.' }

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

$notices = Join-Path $publish $build.NoticesFileName
if (-not (Test-Path -LiteralPath $notices -PathType Leaf)) {
    throw "Missing $($build.NoticesFileName) in the Windows x64 publish folder."
}
$text = Get-Content -LiteralPath $notices -Raw -Encoding UTF8
$terms = Get-Content -LiteralPath $termsPath -Raw -Encoding UTF8
foreach ($component in 'Microsoft Windows ML Runtime', 'Microsoft Windows App SDK') {
    if ($terms -notmatch $component) { throw "Missing terms for $component." }
}
$licenses = $text -split '(?m)^Text \d+\r?\n' | Where-Object { $_ -match '^MICROSOFT SOFTWARE LICENSE TERMS' }
$expected = ($licenses | ForEach-Object { $_.Trim() }) -join "`r`n`r`n"
if (($terms -replace '\r?\n', "`r`n") -cne $expected) {
    throw 'The wizard must include exactly the Microsoft license texts from the notices.'
}
foreach ($library in $manifest.libraries.PSObject.Properties) {
    if ($library.Value.type -eq 'package' -and !$text.Contains("Package: $($library.Name)`r`n")) {
        throw "Missing notice for $($library.Name)."
    }
    if ($library.Value.type -eq 'runtimepack' -and !$text.Contains("`r`n$($library.Name)`r`n")) {
        throw "Missing runtime pack notice for $($library.Name)."
    }
}
$references = [regex]::Matches($text, '(?m)^See text (\d+) for ') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
if (!$references) { throw 'Missing license references from restored packages.' }
foreach ($number in $references) {
    if ($text -notmatch "(?m)^Text $number\r?\n\s*(?!Text \d+\r?$)\S") {
        throw "Missing license text $number."
    }
}
foreach ($required in 'UninsIS', 'InnoDependencyInstaller', 'libssh2', 'Brotli', 'OpenSSL',
    'GNU LESSER GENERAL PUBLIC LICENSE', 'GNU GENERAL PUBLIC LICENSE', 'Apache License') {
    if (!$text.Contains($required)) { throw "Missing third-party text for $required." }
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
