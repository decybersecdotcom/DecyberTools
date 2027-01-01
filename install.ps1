param([string]$Repository = "decybersecdotcom/DecyberTools", [switch]$Silent)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
function Fail([string]$Message) { Write-Host "ERROR: $Message" -ForegroundColor Red; exit 1 }
$headers=@{"User-Agent"="DecyberTools-Installer"}
try {$release=Invoke-RestMethod -Uri "https://api.github.com/repos/$Repository/releases/latest" -Headers $headers} catch {Fail "No se pudo consultar GitHub: $($_.Exception.Message)"}
$setup=$release.assets|Where-Object {$_.name -match '^DecyberTools-Setup-.*\.exe$'}|Select-Object -First 1
$hashes=$release.assets|Where-Object {$_.name -eq 'SHA256SUMS.txt'}|Select-Object -First 1
if(-not $setup){Fail "La release no contiene el instalador oficial."}; if(-not $hashes){Fail "Falta SHA256SUMS.txt."}
$temp=Join-Path $env:TEMP ("DecyberTools-"+[guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $temp|Out-Null
try {
 $setupPath=Join-Path $temp $setup.name; $hashPath=Join-Path $temp 'SHA256SUMS.txt'
 Invoke-WebRequest $setup.browser_download_url -OutFile $setupPath -Headers $headers
 Invoke-WebRequest $hashes.browser_download_url -OutFile $hashPath -Headers $headers
 $line=Get-Content $hashPath|Where-Object {$_ -match [regex]::Escape($setup.name)}|Select-Object -First 1
 if(-not $line){Fail "No existe hash publicado para el instalador."}
 $expected=($line -split '\s+')[0].ToUpperInvariant(); $actual=(Get-FileHash $setupPath -Algorithm SHA256).Hash.ToUpperInvariant()
 if($expected -ne $actual){Fail "SHA-256 incorrecto. Instalación cancelada."}; Write-Host "SHA-256 correcto" -ForegroundColor Green
 $sig=Get-AuthenticodeSignature $setupPath
 if($sig.Status -ne 'Valid'){Fail "Firma Authenticode no válida: $($sig.Status)"}; Write-Host "Firma válida: $($sig.SignerCertificate.Subject)" -ForegroundColor Green
 $args=@(); if($Silent){$args+= '/VERYSILENT';$args+='/NORESTART'}
 $proc=Start-Process $setupPath -ArgumentList $args -Wait -PassThru
 if($proc.ExitCode -ne 0){Fail "El instalador terminó con código $($proc.ExitCode)."}
 Write-Host "Instalación completada." -ForegroundColor Green
} finally {Remove-Item -Recurse -Force $temp -ErrorAction SilentlyContinue}
