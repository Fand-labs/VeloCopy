# Smoke test do motor VeloCopy via modo CLI (sem janela).
# Uso: powershell -ExecutionPolicy Bypass -File tests\smoke.ps1
# (script em ASCII puro de proposito; nomes unicode sao gerados via [char])
param([string]$Configuration = "Release")
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root "src\bin\$Configuration\net10.0-windows\VeloCopy.exe"
if (-not (Test-Path $exe)) { throw "Compile primeiro: dotnet build -c $Configuration" }

$t = Join-Path (Split-Path -Parent $PSScriptRoot) ".smoke"
Remove-Item $t -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $t | Out-Null

$unicodeName = ([string][char]0xE7) + ([string][char]0xE3) + "o-unicode.txt"  # "cao-unicode" com acentos

function New-Tree($dir) {
    New-Item -ItemType Directory "$dir\sub\deep\empty" -Force | Out-Null
    Set-Content "$dir\a.txt" "hello" -NoNewline
    Set-Content "$dir\sub\b.txt" "world" -NoNewline
    Set-Content "$dir\sub\deep\$unicodeName" "acentos" -NoNewline
    $big = "$dir\big.bin"
    $fs = [IO.File]::Create($big)
    $fs.SetLength(80MB)
    $header = [Text.Encoding]::UTF8.GetBytes("VELOCOPY-HEADER")
    $fs.Write($header, 0, $header.Length)
    $fs.Close()
}

function TreeHash($rootPath) {
    if (-not (Test-Path $rootPath)) { return @() }
    Get-ChildItem $rootPath -Recurse -File | Sort-Object FullName | ForEach-Object {
        "{0}:{1}" -f $_.FullName.Substring($rootPath.Length), (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    }
}

function Run-Cli([string[]]$argv) {
    $out = Join-Path $t "out.txt"
    $p = Start-Process $exe -ArgumentList $argv -Wait -PassThru `
        -RedirectStandardOutput $out -RedirectStandardError (Join-Path $t "err.txt")
    Get-Content $out -ErrorAction SilentlyContinue | Select-Object -Last 6 | ForEach-Object { Write-Host "   $_" -ForegroundColor DarkGray }
    return $p.ExitCode
}

# 1) copia com verificacao
$src = "$t\src"; $dst = "$t\dst"
New-Tree $src
$code = Run-Cli @('--cli', '--verify', "--to=$dst", $src)
if ($code -ne 0) { throw "Copia falhou (exit $code)" }
if (Compare-Object (TreeHash $src) (TreeHash "$dst\src")) { throw "Copia: conteudo diferente!" }
Write-Host "OK: copia identica (com verify)" -ForegroundColor Green

# 2) pular existentes
$code = Run-Cli @('--cli', '--no-overwrite', "--to=$dst", $src)
if ($code -ne 0) { throw "Skip falhou (exit $code)" }
Write-Host "OK: no-overwrite" -ForegroundColor Green

# 2b) parada suave (terminar arquivo atual e parar)
$dstStop = "$t\dst_stop"
$code = Run-Cli @('--cli', '--stop-after-ms=200', "--to=$dstStop", $src)
if ($code -ne 0) { throw "Parada suave falhou (exit $code)" }
if (-not (Test-Path $src)) { throw "Parada suave: origem sumiu!" }
Write-Host "OK: parada suave (origem intacta, destino parcial)" -ForegroundColor Green

# 2c) pular arquivo em andamento (arquivo grande para a janela de tempo ser confiavel)
$skipSrc = "$t\skip_src"
New-Item -ItemType Directory $skipSrc -Force | Out-Null
$fs = [IO.File]::Create("$skipSrc\huge.bin"); $fs.SetLength(800MB); $fs.Close()
Set-Content "$skipSrc\pequeno.txt" 'oi' -NoNewline
$dstSkip = "$t\dst_skip"
$code = Run-Cli @('--cli', '--skip-after-ms=200', "--to=$dstSkip", $skipSrc)
if ($code -ne 0) { throw "Skip falhou (exit $code)" }
$outTxt = Get-Content (Join-Path $t 'out.txt') -Raw
if ($outTxt -notmatch '\(pulado\)') { throw "Skip: nenhum arquivo pulado" }
if (Test-Path "$dstSkip\skip_src\huge.bin") { throw "Skip: parcial ficou no destino" }
Write-Host "OK: pular arquivo" -ForegroundColor Green

# 3) mover no mesmo volume
$src2 = "$t\src2"; $dst2 = "$t\dst2"
New-Tree $src2
$expected = TreeHash $src2
$code = Run-Cli @('--cli', '--move', "--to=$dst2", $src2)
if ($code -ne 0) { throw "Move falhou (exit $code)" }
if (Test-Path $src2) { throw "Move: origem ainda existe" }
if (Compare-Object $expected (TreeHash "$dst2\src2")) { throw "Move: conteudo diferente!" }
Write-Host "OK: mover mesmo volume" -ForegroundColor Green

# 4) mover entre volumes (se houver outro disco)
$other = (Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Name -ne 'C' -and $_.Free -gt 1GB } | Select-Object -First 1)
if ($other) {
    $dst3 = "$($other.Name):\velocopy_smoke_dst"
    Remove-Item $dst3 -Recurse -Force -ErrorAction SilentlyContinue
    $src3 = "$t\src3"
    New-Tree $src3
    $expected = TreeHash $src3
    $code = Run-Cli @('--cli', '--move', "--to=$dst3", $src3)
    if ($code -ne 0) { throw "Move cross-volume falhou (exit $code)" }
    if (Test-Path $src3) { throw "Move cross-volume: origem ainda existe" }
    if (Compare-Object $expected (TreeHash "$dst3\src3")) { throw "Move cross-volume: conteudo diferente!" }
    Remove-Item $dst3 -Recurse -Force
    Write-Host "OK: mover entre volumes ($($other.Name):)" -ForegroundColor Green
} else {
    Write-Host "SKIP: sem outro volume disponivel" -ForegroundColor Yellow
}

Remove-Item $t -Recurse -Force
Write-Host "`nTUDO OK" -ForegroundColor Green
