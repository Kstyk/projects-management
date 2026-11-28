<#
.SYNOPSIS
    Builds the installer (Setup.exe) and the update packages for Projects Management.

.DESCRIPTION
    1. Publishes the app as a self-contained win-x64 build (no .NET needed on the target PC).
    2. Packs it with Velopack, which produces:
         - ProjectsManagement-win-Setup.exe   the installer you run on a new computer
         - *.nupkg + releases.win.json         what installed copies download when updating

    The GitHub Actions workflow (.github/workflows/release.yml) runs the same steps and uploads
    the result to GitHub Releases. Use this script to build an installer locally.

.EXAMPLE
    ./build/Publish-Release.ps1 -Version 0.2.0
#>
param(
    [Parameter(Mandatory)]
    [string] $Version
)

$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$publishDir = Join-Path $root 'artifacts/publish'
$releaseDir = Join-Path $root 'artifacts/releases'
$project = Join-Path $root 'src/ProjectsManagement.Desktop/ProjectsManagement.Desktop.csproj'
$icon = Join-Path $root 'src/ProjectsManagement.Desktop/Assets/app.ico'

Push-Location $root
try {
    dotnet tool restore

    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

    dotnet publish $project `
        --configuration Release `
        --runtime win-x64 `
        --self-contained `
        --output $publishDir `
        -p:Version=$Version

    dotnet vpk pack `
        --packId ProjectsManagement `
        --packVersion $Version `
        --packTitle 'Projects Management' `
        --packAuthors 'Projects Management contributors' `
        --packDir $publishDir `
        --mainExe ProjectsManagement.exe `
        --icon $icon `
        --outputDir $releaseDir

    Write-Host "`nInstaller ready: $(Join-Path $releaseDir 'ProjectsManagement-win-Setup.exe')" -ForegroundColor Green
}
finally {
    Pop-Location
}
