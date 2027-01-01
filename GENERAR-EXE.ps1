$ErrorActionPreference = "Stop"

Write-Host "Compilando Decyber Tools V0.9..." -ForegroundColor Cyan

$Project = Join-Path $PSScriptRoot "DecyberTools.csproj"
$OutDir  = Join-Path $PSScriptRoot "dist\DecyberTools-V0.9"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "No se ha encontrado dotnet. Instala .NET SDK 10."
}

$sdk = dotnet --version
Write-Host "SDK detectado: $sdk"

if (Test-Path $OutDir) {
    Remove-Item $OutDir -Recurse -Force
}

dotnet restore $Project
if ($LASTEXITCODE -ne 0) { throw "La restauracion ha fallado." }

dotnet publish $Project `
    -c Release `
    -f net10.0-windows `
    --self-contained false `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -p:PublishReadyToRun=false `
    -o $OutDir `
    --no-restore

if ($LASTEXITCODE -ne 0) { throw "La publicacion ha fallado." }

$Exe = Join-Path $OutDir "DecyberTools.exe"
if (-not (Test-Path $Exe)) {
    $candidate = Get-ChildItem $OutDir -Filter "*.exe" | Select-Object -First 1
    if ($candidate) {
        Rename-Item $candidate.FullName "DecyberTools.exe"
    }
}

Write-Host ""
Write-Host "Publicacion completada:" -ForegroundColor Green
Write-Host $OutDir
Write-Host ""
Write-Host "NOTA: esta compilacion requiere .NET Desktop Runtime 10 en el PC destino." -ForegroundColor Yellow
