# Gera os pacotes de distribuicao:
#   dist\VeloCopy-<versao>-portable.zip   (um exe auto-contido, roda de qualquer pasta)
#   dist\VeloCopy-<versao>-installer.zip  (exe + Instalar.cmd)
param([string]$Version = "0.2.0")
$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$dist = Join-Path $root "dist"
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $dist | Out-Null

Write-Host "Publicando (win-x64, auto-contido, arquivo unico)..."
dotnet publish (Join-Path $root "src") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o (Join-Path $dist "portable") --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }

Compress-Archive (Join-Path $dist "portable\VeloCopy.exe") (Join-Path $dist "VeloCopy-$Version-portable.zip") -Force

$inst = Join-Path $dist "installer"
New-Item -ItemType Directory $inst | Out-Null
Copy-Item (Join-Path $dist "portable\VeloCopy.exe") $inst
Copy-Item (Join-Path $root "installer\install.ps1") $inst
Copy-Item (Join-Path $root "installer\uninstall.ps1") $inst
Copy-Item (Join-Path $root "installer\Instalar.cmd") $inst
Compress-Archive (Join-Path $inst "*") (Join-Path $dist "VeloCopy-$Version-installer.zip") -Force

Write-Host ""
Get-ChildItem $dist -File | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table
Write-Host "Pacotes prontos em: $dist" -ForegroundColor Green
