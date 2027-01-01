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

1. Sube los cambios a `main`. GitHub Actions comprueba que todo se genera y deja los archivos en la ejecución.
2. Cambia `<Version>` en `DecyberTools.csproj`, que es el único sitio donde se indica. Crea una etiqueta con el mismo número (`v4.0.0`) y súbela. Se crea un **borrador** de Release con el Setup, el ZIP y `SHA256SUMS.txt`.
3. Revisa el borrador en GitHub y pulsa Publicar.

`install.ps1` solo se incluye si el Setup está firmado, porque exige una firma válida.
