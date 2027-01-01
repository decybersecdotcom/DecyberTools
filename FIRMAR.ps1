param([Parameter(Mandatory=$true)][string]$File,[string]$TimestampUrl="http://timestamp.digicert.com")
$ErrorActionPreference="Stop"
$signtool=(Get-Command signtool.exe -ErrorAction SilentlyContinue).Source
if(-not $signtool){$signtool=Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue|Sort-Object FullName -Descending|Select-Object -First 1 -ExpandProperty FullName}
if(-not $signtool){throw "No se encuentra signtool.exe. Instala Windows SDK."}
$cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert|Where-Object {$_.NotAfter -gt (Get-Date)}|Sort-Object NotAfter -Descending|Select-Object -First 1
if(-not $cert){throw "No hay certificado Code Signing válido en Cert:\CurrentUser\My."}
& $signtool sign /sha1 $cert.Thumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $File
if($LASTEXITCODE -ne 0){throw "Falló la firma."}
$s=Get-AuthenticodeSignature $File; if($s.Status -ne 'Valid'){throw "Firma no válida: $($s.Status)"}
Write-Host "Firmado: $File" -ForegroundColor Green
