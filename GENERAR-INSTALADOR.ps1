param([switch]$SinCompilar)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if (-not $SinCompilar) { & (Join-Path $root "GENERAR-EXE.ps1") }

function Find-Iscc {
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host "Inno Setup no esta instalado. Instalando..." -ForegroundColor Yellow
    if (Get-Command winget -ErrorAction SilentlyContinue) { winget install --id JRSoftware.InnoSetup --exact --silent --accept-source-agreements --accept-package-agreements }
    elseif (Get-Command choco -ErrorAction SilentlyContinue) { choco install innosetup -y --no-progress }
    $iscc = Find-Iscc
}
if (-not $iscc) { throw "No se pudo instalar Inno Setup. Instala JRSoftware.InnoSetup y vuelve a ejecutar este script." }

Remove-Item (Join-Path $root "installer") -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Creando Setup.exe..." -ForegroundColor Cyan
$version = ([xml](Get-Content (Join-Path $root "DecyberTools.csproj") -Raw -Encoding UTF8)).SelectSingleNode("//Version").InnerText
& $iscc "/DMyAppVersion=$version" (Join-Path $root "DecyberTools.iss")
if ($LASTEXITCODE -ne 0) { throw "La creacion del instalador ha fallado." }

$setup = Join-Path $root "installer\WinGetbydecybersec-setup.exe"
Write-Host ""; Write-Host "OK. Instalador generado en:" -ForegroundColor Green; Write-Host $setup
