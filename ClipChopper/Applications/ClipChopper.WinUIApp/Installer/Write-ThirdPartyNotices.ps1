# Run after dotnet publish. The dependency list selects packages from the local restore.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $DepsFile,
    [Parameter(Mandatory)][string] $AssetsFile,
    [Parameter(Mandatory)][string] $OutputFile,
    [Parameter(Mandatory)][string] $MicrosoftTermsFile,
    [Parameter(Mandatory)][string] $RepositoryUrl
)

$ErrorActionPreference = 'Stop'
$deps = Get-Content -LiteralPath $DepsFile -Raw -Encoding UTF8 | ConvertFrom-Json
$assets = Get-Content -LiteralPath $AssetsFile -Raw -Encoding UTF8 | ConvertFrom-Json
$packages = $deps.libraries.PSObject.Properties | Where-Object { $_.Value.type -in 'package', 'runtimepack' } | Sort-Object Name
if (!$packages) { throw "No runtime packages in $DepsFile." }

$supplement = [IO.File]::ReadAllText("$PSScriptRoot\Notices.txt").Replace('@RepositoryUrl@', $RepositoryUrl)
$reviewed = $supplement -split '\r?\n'
$notices = [System.Text.StringBuilder]::new()
$null = $notices.AppendLine('Third-party software')
$null = $notices.AppendLine('See the end of this file for the license texts and notices.')
$contents = [System.Collections.Generic.List[string]]::new()
$terms = [System.Collections.Generic.List[string]]::new()
foreach ($package in $packages) {
    $id, $version = $package.Name.Split('/')
    if ($package.Value.type -eq 'runtimepack') {
        if ($reviewed -notcontains $package.Name) { throw "Review the runtime pack $($package.Name) in Notices.txt." }
        continue
    }
    $folder = $null
    foreach ($root in $assets.packageFolders.PSObject.Properties.Name) {
        $candidate = Join-Path $root $package.Value.path
        if (Test-Path -LiteralPath "$candidate\$id.nuspec" -PathType Leaf) {
            $folder = [IO.Path]::GetFullPath($candidate)
            break
        }
    }
    if (!$folder) { throw "Cannot find the restored package $($package.Name)." }

    $metadata = ([xml](Get-Content -LiteralPath "$folder\$id.nuspec" -Raw -Encoding UTF8)).package.metadata
    $license = $metadata.license.InnerText
    if (!$license) { $license = $metadata.licenseUrl }
    if (!$license) { throw "Missing license metadata for $($package.Name)." }
    $null = $notices.AppendLine().AppendLine("Package: $($package.Name)").AppendLine($metadata.copyright)
    $null = $notices.AppendLine("https://www.nuget.org/packages/$id/$version")
    $null = $notices.AppendLine("License: $license")
    $texts = @(Get-ChildItem -LiteralPath $folder -File | Where-Object {
        $_.Extension -in '', '.txt', '.md' -and
            $_.BaseName -in 'LICENSE', 'NOTICE', 'ThirdPartyNotices', 'THIRD-PARTY-NOTICES', 'COPYING'
    })
    $requiresTerms = $id -like 'Microsoft.WindowsAppSDK*' -or $id -eq 'Microsoft.Windows.AI.MachineLearning'
    if ($requiresTerms -and $metadata.license.type -ne 'file') {
        throw "Expected a license file for $($package.Name)."
    }
    if ($metadata.license.type -eq 'file') {
        $declared = $license.Replace('/', '\')
        $path = [IO.Path]::GetFullPath((Join-Path $folder $declared))
        if (!$path.StartsWith("$folder\", [StringComparison]::OrdinalIgnoreCase) -or
            [IO.Path]::GetExtension($path) -notin '', '.txt', '.md') {
            throw "Review the license file for $($package.Name)."
        }
        $texts += Get-Item -LiteralPath $path
        if ($requiresTerms) {
            $licenseText = [IO.File]::ReadAllText($path).Trim()
            if (!$terms.Contains($licenseText)) { $terms.Add($licenseText) }
        }
    } elseif (!($texts | Where-Object { $_.BaseName -in 'LICENSE', 'COPYING' }) -and $reviewed -notcontains $package.Name) {
        throw "Review $($package.Name) and add its license to Notices.txt."
    }
    foreach ($file in ($texts | Sort-Object FullName -Unique)) {
        $text = [IO.File]::ReadAllText($file.FullName)
        if ([string]::IsNullOrWhiteSpace($text)) { throw "Empty notice in $($package.Name): $($file.Name)" }
        $index = $contents.IndexOf($text)
        if ($index -lt 0) {
            $index = $contents.Count
            $contents.Add($text)
        }
        $null = $notices.AppendLine("See text $($index + 1) for $($file.Name).")
    }
}

$null = $notices.AppendLine().AppendLine($supplement)
for ($index = 0; $index -lt $contents.Count; $index++) {
    $null = $notices.AppendLine().AppendLine("Text $($index + 1)").AppendLine($contents[$index])
}
$output = $notices.ToString() -replace '\r?\n', "`r`n"
if ($output.Contains([char]0xFFFD)) { throw 'A notice contains an unreadable character.' }
if (!$terms.Count) { throw 'Missing Microsoft component terms for setup.' }
[IO.File]::WriteAllText($MicrosoftTermsFile, ($terms -join "`r`n`r`n"), [Text.Encoding]::UTF8)
[IO.File]::WriteAllText($OutputFile, $output, [Text.Encoding]::UTF8)
