# Publicación segura

Incluye dos canales: Setup.exe firmado e instalador PowerShell.

`install.ps1` consulta la última GitHub Release, descarga el Setup, verifica SHA-256 y exige una firma Authenticode válida antes de ejecutarlo.

Repositorio configurado: `decybersecdotcom/DecyberTools`.

Para firma local necesitas un certificado de Code Signing instalado en `Cert:\CurrentUser\My` y `signtool.exe` del Windows SDK. Ejecuta `PREPARAR-RELEASE.ps1`: firma si encuentra un certificado y, si no, genera los archivos sin firmar.

Para GitHub Actions configura secretos `CODE_SIGNING_PFX` (PFX en Base64) y `CODE_SIGNING_PASSWORD`. Nunca subas el PFX ni su contraseña al repositorio.
