<#
.SYNOPSIS
Packs the OfficeIMO packages needed for Excel conversion into a local NuGet feed.
.DESCRIPTION
Builds local versions of the Excel engine, the PDF/HTML/CSV adapters, and every
OfficeIMO package they depend on. All packages share one local version, so the
packed nuspecs reference each other instead of nuget.org. The output folder is
committed to this repository so another machine can consume the packages after
a git pull.
.PARAMETER Version
Package version for every packed OfficeIMO package. Increment it when rebuilding
so a consumer does not keep the previous build in its NuGet cache.
.PARAMETER OutputPath
Folder that receives the .nupkg files. Defaults to local-nuget in the repository root.
.PARAMETER Dotnet
dotnet executable used to pack. Pass a full path when the machine has several SDKs.
.EXAMPLE
./Build/Build-LocalPackages.ps1
#>
[CmdletBinding()]
param(
    [string] $Version = '4.0.0-local.4',
    [string] $OutputPath = (Join-Path $PSScriptRoot '..\local-nuget'),
    [string] $Dotnet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$output = [IO.Path]::GetFullPath($OutputPath)
$projects = @(
    'Sources/OfficeIMO.Core/OfficeIMO.Core.csproj'
    'Sources/OfficeIMO.Csv/OfficeIMO.Csv.csproj'
    'Sources/OfficeIMO.Excel/OfficeIMO.Excel.csproj'
    'Sources/OfficeIMO.Excel.Csv/OfficeIMO.Excel.Csv.csproj'
    'Sources/OfficeIMO.Pdf/OfficeIMO.Pdf.csproj'
    'Sources/OfficeIMO.Excel.Pdf/OfficeIMO.Excel.Pdf.csproj'
    'Sources/OfficeIMO.Html.Core/OfficeIMO.Html.Core.csproj'
    'Sources/OfficeIMO.Html.AngleSharp/OfficeIMO.Html.AngleSharp.csproj'
    'Sources/OfficeIMO.Html/OfficeIMO.Html.csproj'
    'Sources/OfficeIMO.Excel.Html/OfficeIMO.Excel.Html.csproj'
)

New-Item -ItemType Directory -Path $output -Force | Out-Null
Get-ChildItem -LiteralPath $output -Filter '*.nupkg' -File | Remove-Item -Force

foreach ($project in $projects) {
    $projectPath = Join-Path $repositoryRoot $project
    Write-Host "Packing $project ($Version)"
    & $Dotnet pack $projectPath -c Release --nologo -p:NuGetAudit=false "-p:Version=$Version" -o $output
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet pack failed for $project"
    }
}

$expectedPackages = @(
    'OfficeIMO.Core'
    'OfficeIMO.Csv'
    'OfficeIMO.Excel'
    'OfficeIMO.Excel.Csv'
    'OfficeIMO.Pdf'
    'OfficeIMO.Excel.Pdf'
    'OfficeIMO.Html.Core'
    'OfficeIMO.Html.AngleSharp'
    'OfficeIMO.Html'
    'OfficeIMO.Excel.Html'
)
foreach ($package in $expectedPackages) {
    $packagePath = Join-Path $output "$package.$Version.nupkg"
    if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
        throw "Missing packed package: $packagePath"
    }
}

Write-Host "Packed $($expectedPackages.Count) packages into $output"
