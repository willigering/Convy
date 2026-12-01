# Convy Build-Skript (Windows, PowerShell 7+)
# Erzeugt: artifacts\publish\Convy-0.1.0.exe (portabel, eigenständig)
param(
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

[xml]$props = Get-Content Directory.Build.props
$version = $props.Project.PropertyGroup.Version | Select-Object -First 1
Write-Host "Convy $version" -ForegroundColor Magenta

if (-not $SkipTests) {
    dotnet test tests/Convy.Core.Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests fehlgeschlagen" }
}

$out = Join-Path $PSScriptRoot 'artifacts\publish'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish src/Convy.App/Convy.App.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw "Publish fehlgeschlagen" }

Get-ChildItem $out -Filter 'Convy-*.exe' | Remove-Item -Force
$exe = Join-Path $out "Convy-$version.exe"
Move-Item (Join-Path $out 'Convy.exe') $exe
Write-Host "EXE: $exe"

$portable = Join-Path $PSScriptRoot "artifacts\Convy-$version-portable"
if (Test-Path $portable) { Remove-Item $portable -Recurse -Force }
New-Item -ItemType Directory $portable | Out-Null
Copy-Item $exe $portable
Set-Content (Join-Path $portable 'portable.txt') "Diese Datei sorgt dafür, dass Convy seine Einstellungen im Ordner 'Convy-Daten' neben der EXE speichert." -Encoding utf8
Copy-Item README.md, LICENSE, THIRD-PARTY-NOTICES.md $portable
Compress-Archive -Path "$portable\*" -DestinationPath "$portable.zip" -Force
Write-Host "ZIP: $portable.zip"
Write-Host "Fertig." -ForegroundColor Green
