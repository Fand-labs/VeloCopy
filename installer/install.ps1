# Instalador do VeloCopy (por usuario, sem precisar de admin).
# Uso: clique em Instalar.cmd, ou:
#   powershell -ExecutionPolicy Bypass -File install.ps1
param([string]$Source = $PSScriptRoot)
$ErrorActionPreference = "Stop"

$appDir = Join-Path $env:LOCALAPPDATA "Programs\VeloCopy"
$exeSrc = Join-Path $Source "VeloCopy.exe"
if (-not (Test-Path $exeSrc)) { throw "VeloCopy.exe nao encontrado em $Source" }

New-Item -ItemType Directory $appDir -Force | Out-Null
Copy-Item $exeSrc (Join-Path $appDir "VeloCopy.exe") -Force
Copy-Item (Join-Path $Source "uninstall.ps1") $appDir -Force

$exe = Join-Path $appDir "VeloCopy.exe"

# menu de contexto do Explorer + "Enviar para"
Start-Process $exe -ArgumentList '--install-shell' -Wait

# atalho no Menu Iniciar
$startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut((Join-Path $startMenu "VeloCopy.lnk"))
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $appDir
$lnk.IconLocation = "$exe,0"
$lnk.Save()

# entrada em "Aplicativos instalados"
$uninst = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VeloCopy"
New-Item $uninst -Force | Out-Null
Set-ItemProperty $uninst DisplayName "VeloCopy"
Set-ItemProperty $uninst DisplayVersion "0.2.0"
Set-ItemProperty $uninst Publisher "Fand-labs"
Set-ItemProperty $uninst DisplayIcon "$exe,0"
Set-ItemProperty $uninst InstallLocation $appDir
Set-ItemProperty $uninst UninstallString "powershell -ExecutionPolicy Bypass -File `"$appDir\uninstall.ps1`""
Set-ItemProperty $uninst NoModify 1 -Type DWord
Set-ItemProperty $uninst NoRepair 1 -Type DWord

Write-Host ""
Write-Host "VeloCopy instalado em: $appDir" -ForegroundColor Green
Write-Host "Menu de contexto do Explorer e atalho no Menu Iniciar criados." -ForegroundColor Green
Write-Host "Para desinstalar: Configuracoes > Aplicativos > VeloCopy (ou uninstall.ps1)." -ForegroundColor DarkGray
