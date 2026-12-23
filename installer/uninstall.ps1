# Desinstalador do VeloCopy.
$ErrorActionPreference = "SilentlyContinue"
$appDir = Join-Path $env:LOCALAPPDATA "Programs\VeloCopy"
$exe = Join-Path $appDir "VeloCopy.exe"

if (Test-Path $exe) { Start-Process $exe -ArgumentList '--uninstall-shell' -Wait }

Remove-Item (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\VeloCopy.lnk") -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VeloCopy" -Recurse -Force
Start-Sleep -Milliseconds 400
Remove-Item $appDir -Recurse -Force

Write-Host "VeloCopy removido." -ForegroundColor Green
