# Abre Decyber Tools sin instalarlo:
#   irm https://raw.githubusercontent.com/decybersecdotcom/DecyberTools/main/run.ps1 | iex
# Descarga el ZIP portable de la ultima version publicada, comprueba su SHA-256 y lo abre. No pide administrador.
# Lo guarda en %LOCALAPPDATA%\DecyberTools\portable para no descargarlo cada vez; para quitarlo, borra esa carpeta.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    # Se usa la web y no la API: la API solo admite 60 consultas por hora desde cada conexion.
    $latest = 'https://github.com/decybersecdotcom/DecyberTools/releases/latest'
    $downloads = 'https://github.com/decybersecdotcom/DecyberTools/releases/download/'
    $zipName = 'WinGetbydecybersec-portable.zip'
    $base = Join-Path $env:LOCALAPPDATA 'DecyberTools\portable'
    $headers = @{ 'User-Agent' = 'DecyberTools-Launcher' }

    function Find-Saved {
        Get-ChildItem $base -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path (Join-Path $_.FullName 'sha256.txt') } |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    function Open-App([string]$Folder) {
        $exe = Join-Path $Folder 'DecyberTools.exe'
        # Desde un PowerShell de administrador la aplicacion heredaria ese permiso y WinGet fallaria con algunos programas.
        # Se abre a traves del Explorador, que usa los permisos normales, si es del mismo usuario.
        $me = [Security.Principal.WindowsIdentity]::GetCurrent()
        $admin = ([Security.Principal.WindowsPrincipal]$me).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        if ($admin -and (Get-Process explorer -IncludeUserName -ErrorAction SilentlyContinue | Where-Object { $_.UserName -eq $me.Name })) {
            Write-Host 'Se abre sin permisos de administrador; los pedira cuando hagan falta.'
            Start-Process explorer.exe -ArgumentList ('"' + $exe + '"')
        }
        else { Start-Process $exe -WorkingDirectory $Folder }
    }

    $temp = $null
    try {
        if (-not [Environment]::Is64BitOperatingSystem) { throw 'Decyber Tools necesita Windows de 64 bits.' }
        Write-Host 'Buscando la ultima version de Decyber Tools...' -ForegroundColor Cyan
        try {
            # GitHub responde con la direccion de la ultima version: .../releases/tag/v4.0.0
            $request = [Net.WebRequest]::Create($latest)
            $request.AllowAutoRedirect = $false
            $request.UserAgent = $headers['User-Agent']
            $request.Timeout = 20000
            $response = $request.GetResponse()
            $location = [string]$response.Headers['Location']
            $response.Close()
        }
        catch {
            if ($saved = Find-Saved) {
                Write-Host "No se pudo consultar GitHub. Se abre la version guardada: $($saved.Name)" -ForegroundColor Yellow
                Open-App $saved.FullName
                return
            }
            throw "No se pudo consultar GitHub: $($_.Exception.Message)"
        }

        if ($location -notmatch '/releases/tag/') { throw 'Todavia no hay ninguna version publicada en GitHub.' }
        $tag = ($location -split '/releases/tag/', 2)[1]
        if ($tag -notmatch '^v?\d+(\.\d+){1,3}$') { throw "Version no reconocida: $tag" }

        New-Item -ItemType Directory $base -Force | Out-Null
        $temp = Join-Path $base ('tmp-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory $temp | Out-Null
        $sumsPath = Join-Path $temp 'SHA256SUMS.txt'
        Invoke-WebRequest "$downloads$tag/SHA256SUMS.txt" -OutFile $sumsPath -Headers $headers -UseBasicParsing
        $expected = Get-Content $sumsPath | ForEach-Object { if ($_ -match ('^([0-9A-Fa-f]{64})\s+\*?' + [regex]::Escape($zipName) + '$')) { $Matches[1].ToUpperInvariant() } } | Select-Object -First 1
        if (-not $expected) { throw 'La version publicada no incluye el SHA-256 del ZIP.' }

        $folder = Join-Path $base $tag
        $mark = Join-Path $folder 'sha256.txt'
        if (-not ((Test-Path $mark) -and (Get-Content $mark -TotalCount 1) -eq $expected -and (Test-Path (Join-Path $folder 'DecyberTools.exe')))) {
            Write-Host "Descargando Decyber Tools $tag..." -ForegroundColor Cyan
            $zipPath = Join-Path $temp $zipName
            Invoke-WebRequest "$downloads$tag/$zipName" -OutFile $zipPath -Headers $headers -UseBasicParsing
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
