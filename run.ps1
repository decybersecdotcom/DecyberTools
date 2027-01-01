# Abre Decyber Tools sin instalarlo:
#   irm https://raw.githubusercontent.com/decybersecdotcom/DecyberTools/main/run.ps1 | iex
# Descarga el ZIP portable de la ultima version publicada, comprueba su SHA-256 y lo abre. No pide administrador.
# Lo guarda en %LOCALAPPDATA%\DecyberTools\portable para no descargarlo cada vez; para quitarlo, borra esa carpeta.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $api = 'https://api.github.com/repos/decybersecdotcom/DecyberTools/releases/latest'
    $downloads = 'https://github.com/decybersecdotcom/DecyberTools/releases/download/'
    $zipName = 'WinGetbydecybersec-portable.zip'
    $base = Join-Path $env:LOCALAPPDATA 'DecyberTools\portable'
    $headers = @{ 'User-Agent' = 'DecyberTools-Launcher' }

    function Find-Saved {
        Get-ChildItem $base -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path (Join-Path $_.FullName 'sha256.txt') } |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    function Open-App([string]$Folder) { Start-Process (Join-Path $Folder 'DecyberTools.exe') -WorkingDirectory $Folder }

    $temp = $null
    try {
        if (-not [Environment]::Is64BitOperatingSystem) { throw 'Decyber Tools necesita Windows de 64 bits.' }
        Write-Host 'Buscando la ultima version de Decyber Tools...' -ForegroundColor Cyan
        try { $release = Invoke-RestMethod $api -Headers $headers -UseBasicParsing }
        catch {
            $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
            if ($status -eq 404) { throw 'Todavia no hay ninguna version publicada en GitHub.' }
            if ($saved = Find-Saved) {
                Write-Host "No se pudo consultar GitHub. Se abre la version guardada: $($saved.Name)" -ForegroundColor Yellow
                Open-App $saved.FullName
                return
            }
            throw "No se pudo consultar GitHub: $($_.Exception.Message)"
        }

        $tag = [string]$release.tag_name
        if ($tag -notmatch '^v?\d+(\.\d+){1,3}$') { throw "Version no reconocida: $tag" }
        $zip = $release.assets | Where-Object { $_.name -eq $zipName } | Select-Object -First 1
        $sums = $release.assets | Where-Object { $_.name -eq 'SHA256SUMS.txt' } | Select-Object -First 1
        if (-not $zip -or -not $sums) { throw 'A la version publicada le faltan archivos.' }
        foreach ($file in $zip, $sums) { if (-not ([string]$file.browser_download_url).StartsWith($downloads)) { throw 'La descarga no es del repositorio oficial.' } }

        New-Item -ItemType Directory $base -Force | Out-Null
        $temp = Join-Path $base ('tmp-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $temp | Out-Null
        $sumsPath = Join-Path $temp 'SHA256SUMS.txt'
        Invoke-WebRequest $sums.browser_download_url -OutFile $sumsPath -Headers $headers -UseBasicParsing
        $expected = Get-Content $sumsPath | ForEach-Object { if ($_ -match ('^([0-9A-Fa-f]{64})\s+\*?' + [regex]::Escape($zipName) + '$')) { $Matches[1].ToUpperInvariant() } } | Select-Object -First 1
        if (-not $expected) { throw 'La version publicada no incluye el SHA-256 del ZIP.' }

        $folder = Join-Path $base $tag
        $mark = Join-Path $folder 'sha256.txt'
        if (-not ((Test-Path $mark) -and (Get-Content $mark -TotalCount 1) -eq $expected -and (Test-Path (Join-Path $folder 'DecyberTools.exe')))) {
            Write-Host "Descargando Decyber Tools $tag..." -ForegroundColor Cyan
            $zipPath = Join-Path $temp $zipName
            Invoke-WebRequest $zip.browser_download_url -OutFile $zipPath -Headers $headers -UseBasicParsing
            if ((Get-FileHash $zipPath -Algorithm SHA256).Hash -ne $expected) { throw 'El SHA-256 no coincide: el archivo llego mal o se ha modificado. No se abre.' }
            Write-Host 'SHA-256 correcto.' -ForegroundColor Green
            $new = Join-Path $temp 'app'
            Expand-Archive $zipPath $new
            if (-not (Test-Path (Join-Path $new 'DecyberTools.exe'))) { throw 'El ZIP no contiene la aplicacion.' }
            Set-Content (Join-Path $new 'sha256.txt') $expected -Encoding ASCII
            if (Test-Path $folder) {
                try { Remove-Item $folder -Recurse -Force } catch { throw 'Cierra Decyber Tools y vuelve a probar.' }
            }
            Move-Item $new $folder
        }
        Write-Host "Abriendo Decyber Tools $tag" -ForegroundColor Green
        Open-App $folder

        # Versiones anteriores: se quitan salvo que esten abiertas.
        $running = @(Get-Process DecyberTools -ErrorAction SilentlyContinue | ForEach-Object { $_.Path })
        Get-ChildItem $base -Directory | Where-Object { $_.FullName -ne $folder -and $_.Name -match '^v?\d' } | ForEach-Object {
            $old = $_.FullName
            if (-not ($running | Where-Object { $_ -like "$old\*" })) { Remove-Item $old -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    catch { Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red }
    finally { if ($temp) { Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue } }
}
