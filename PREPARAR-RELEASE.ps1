# Genera la carpeta "release" con el instalador, el ZIP y los hashes. Firma solo si hay un certificado instalado.
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$app = "$root\dist\DecyberTools"
$setup = "$root\installer\WinGetbydecybersec-setup.exe"
$release = "$root\release"
$sign = [bool](Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.NotAfter -gt (Get-Date) })

& "$root\GENERAR-EXE.ps1"
# Los ejecutables se firman antes de crear el instalador, para que los lleve dentro ya firmados.
if ($sign) { "$app\DecyberTools.exe", "$app\app\DecyberTools.exe", "$app\app\DecyberTools.dll" | ForEach-Object { & "$root\FIRMAR.ps1" -File $_ } }
& "$root\GENERAR-INSTALADOR.ps1" -SinCompilar
if ($sign) { & "$root\FIRMAR.ps1" -File $setup }

Remove-Item -Recurse -Force $release -ErrorAction SilentlyContinue
New-Item -ItemType Directory $release | Out-Null
Compress-Archive "$app\*" "$release\WinGetbydecybersec-portable.zip"
Copy-Item $setup $release
# install.ps1 exige un instalador firmado: sin firma no funcionaria, asi que no se publica.
if ($sign) { Copy-Item "$root\install.ps1" $release }
$lines = Get-ChildItem $release -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)  $($_.Name)" }
$lines | Set-Content -Encoding ASCII "$release\SHA256SUMS.txt"
Write-Host "Release preparada en $release ($(if ($sign) { 'firmada' } else { 'SIN firmar' }))" -ForegroundColor Green
