$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

Write-Host "=== Decyber Tools ===" -ForegroundColor Cyan

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host "No se ha encontrado .NET SDK." -ForegroundColor Red
    Write-Host "Instala .NET 10 SDK o Visual Studio con 'Desarrollo de escritorio con .NET'."
    exit 1
}

Write-Host "Compilando Release..." -ForegroundColor Yellow
dotnet restore
dotnet build -c Release

if ($LASTEXITCODE -eq 0) {
    Write-Host "\nCompilacion terminada correctamente." -ForegroundColor Green
    Write-Host "Salida: bin\Release\net10.0-windows\"
}
