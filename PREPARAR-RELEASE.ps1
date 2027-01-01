$ErrorActionPreference="Stop"
& "$PSScriptRoot\GENERAR-EXE.ps1"
& "$PSScriptRoot\GENERAR-INSTALADOR.ps1"
$portable="$PSScriptRoot\dist\DecyberTools-V0.9\DecyberTools.exe"
$setup="$PSScriptRoot\installer\DecyberTools-Setup-V0.9.exe"
& "$PSScriptRoot\FIRMAR.ps1" -File $portable
& "$PSScriptRoot\FIRMAR.ps1" -File $setup
$release="$PSScriptRoot\release"; Remove-Item -Recurse -Force $release -ErrorAction SilentlyContinue; New-Item -ItemType Directory $release|Out-Null
Compress-Archive "$PSScriptRoot\dist\DecyberTools-V0.9\*" "$release\DecyberTools-Portable-V0.9.zip" -Force
Copy-Item $setup $release; Copy-Item "$PSScriptRoot\install.ps1" $release
$lines=Get-ChildItem $release -File|ForEach-Object {"$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)  $($_.Name)"}; $lines|Set-Content -Encoding ASCII "$release\SHA256SUMS.txt"
Write-Host "Release preparada en $release" -ForegroundColor Green
