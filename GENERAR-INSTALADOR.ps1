$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

Write-Host "Generando ejecutable V0.9..." -ForegroundColor Cyan
& (Join-Path $root "GENERAR-EXE.ps1")
if ($LASTEXITCODE -ne 0) { throw "No se pudo generar el ejecutable." }

$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

if (-not $isccCandidates) {
    Write-Host "Inno Setup no esta instalado. Instalando mediante WinGet..." -ForegroundColor Yellow
    winget install --id JRSoftware.InnoSetup --exact --silent --accept-source-agreements --accept-package-agreements
    if ($LASTEXITCODE -ne 0) { throw "No se pudo instalar Inno Setup. Instala JRSoftware.InnoSetup y vuelve a ejecutar este script." }
    $isccCandidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) }
}

$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) { throw "No se encontro ISCC.exe despues de instalar Inno Setup." }

Remove-Item (Join-Path $root "installer") -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Creando Setup.exe..." -ForegroundColor Cyan
& $iscc (Join-Path $root "DecyberTools.iss")
if ($LASTEXITCODE -ne 0) { throw "La creacion del instalador ha fallado." }

$setup = Join-Path $root "installer\DecyberTools-Setup-V0.9.exe"
Write-Host ""; Write-Host "OK. Instalador generado en:" -ForegroundColor Green; Write-Host $setup
