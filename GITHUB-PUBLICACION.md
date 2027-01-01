# Publicación en GitHub

Repositorio configurado:

`https://github.com/decybersecdotcom/DecyberTools`

## Crear el repositorio

1. Crea en GitHub un repositorio llamado `DecyberTools`.
2. Sube el contenido de este proyecto.
3. No subas certificados `.pfx`, contraseñas ni claves privadas.

## Instalación PowerShell pública

Una vez publicada una Release válida y firmada, los usuarios podrán usar:

```powershell
irm https://raw.githubusercontent.com/decybersecdotcom/DecyberTools/main/install.ps1 | iex
```

El script consulta la última Release, descarga el Setup, verifica SHA-256 y exige firma Authenticode válida antes de instalar.

## Release

Publica como assets al menos:

- `DecyberTools-Setup-V0.9.exe`
- `DecyberTools-Portable-V0.9.zip`
- `SHA256SUMS.txt`
- `install.ps1`

Antes de ofrecer `install.ps1` al público, el Setup debe estar firmado con un certificado Code Signing válido.
