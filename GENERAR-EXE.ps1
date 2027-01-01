$ErrorActionPreference = "Stop"

Write-Host "Compilando Decyber Tools V0.9..." -ForegroundColor Cyan

$Project = Join-Path $PSScriptRoot "DecyberTools.csproj"
$OutDir  = Join-Path $PSScriptRoot "dist\DecyberTools-V0.9"
$AppDir  = Join-Path $OutDir "app"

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
    -o $AppDir `
    --no-restore

if ($LASTEXITCODE -ne 0) { throw "La publicacion ha fallado." }

if (-not (Test-Path (Join-Path $AppDir "DecyberTools.exe"))) { throw "No se ha generado la aplicacion." }

# Lanzador: comprueba que este .NET 10 y, si falta, ofrece instalarlo. Usa el compilador incluido en Windows.
$Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$Exe = Join-Path $OutDir "DecyberTools.exe"
& $Csc -nologo -target:winexe -platform:x64 -optimize+ `
    "-win32icon:$PSScriptRoot\Assets\DecyberTools.ico" "-win32manifest:$PSScriptRoot\Lanzador\app.manifest" `
    -r:System.Net.Http.dll -r:System.Web.Extensions.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll `
    "-out:$Exe" "$PSScriptRoot\Lanzador\Lanzador.cs"
if ($LASTEXITCODE -ne 0) { throw "El lanzador no ha compilado." }

Write-Host ""
Write-Host "Publicacion completada:" -ForegroundColor Green
Write-Host $OutDir
Write-Host ""
Write-Host "Si en el PC de destino falta .NET Desktop Runtime 10, DecyberTools.exe ofrece instalarlo." -ForegroundColor Yellow
