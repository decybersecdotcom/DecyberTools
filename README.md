# Decyber Tools V0.9

Gestor visual de WinGet con tweaks reversibles y herramientas de mantenimiento para Windows 11, con tema claro y oscuro.

El rediseño y las correcciones más recientes están en `CAMBIOS-REDISENO.md`.

## Novedades principales

- Secciones: Inicio, Actualizaciones, Instalar, Instaladas, Tweaks, Rendimiento, Reparar, Actividad y Ajustes.
- 159 tweaks organizados por categorías: Privacidad, Telemetría, Anuncios, Explorador, Inicio, Barra de tareas, Edge, Gaming, Rendimiento, Windows Update, Red, IA/Copilot/Recall, Permisos y Sistema.
- Tarjetas de resumen y panel de detalle para los tweaks.
- Estados y niveles de riesgo con colores.
- Menú contextual de catálogo para Instalar / Desinstalar.
- Detección y protección de componentes especiales como Microsoft Edge.
- Comprobación posterior a desinstalaciones fallidas.
- Valores originales de tweaks guardados para poder restaurarlos.
- Punto de restauración desde la sección de Tweaks.
- Herramientas de reparación de Windows separadas de los tweaks.
- Icono propio para la aplicación y el ejecutable.

## Compilar / generar EXE

Requiere .NET SDK 10 para compilar. Para ejecutar hace falta .NET Desktop Runtime 10: si no está, `DecyberTools.exe` ofrece descargarlo de Microsoft e instalarlo, y después abre la aplicación (que está en la carpeta `app`).

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\GENERAR-EXE.ps1
```

El ejecutable se genera en:

```text
dist\DecyberTools-V0.9\DecyberTools.exe
```

## Nota importante sobre Tweaks

Los ajustes de usuario se aplican en HKCU. Los ajustes de equipo (HKLM) solicitan UAC. Antes de aplicar por primera vez un tweak se guarda el valor original en el perfil local de Decyber Tools para permitir su restauración.

Los ajustes marcados como **Avanzado** no se incluyen automáticamente en los perfiles recomendados.


## V0.9
- Catálogo de **159 tweaks** (la lista anterior de 200 incluía 41 repetidos).
- Se conserva la base funcional validada de V0.9.
- Los ajustes avanzados pueden depender de la edición/build de Windows 11; la interfaz los marca por nivel de riesgo.
- Antes de aplicar cambios masivos se recomienda crear un punto de restauración.

## Novedades V0.9

- Favoritos de tweaks persistentes (columna ⭐ y filtro "Solo favoritos").
- Filtro por nivel de riesgo y por estado.
- Búsqueda de tweaks por nombre, descripción o ID.
- Exportación/importación de perfiles de tweaks en JSON.
- Instalador profesional con Inno Setup: `GENERAR-INSTALADOR.ps1`.
- El instalador coloca la aplicación en Program Files, crea entrada en Inicio, desinstalador y acceso directo de escritorio opcional.

### Generar EXE portable

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\GENERAR-EXE.ps1
```

Salida: `dist\DecyberTools-V0.9\DecyberTools.exe`

### Generar Setup.exe

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\GENERAR-INSTALADOR.ps1
```

Si Inno Setup no está instalado, el script intenta instalarlo con WinGet. La salida será `installer\DecyberTools-Setup-V0.9.exe`.


## V0.9 - Publicación segura
Incluye install.ps1, firma Authenticode, SHA-256, PREPARAR-RELEASE.ps1 y workflow de GitHub Actions. Consulta PUBLICACION-SEGURA.md.


## V0.9

Modo oscuro, cola de operaciones, actualizaciones ignorables, detalles de paquetes, notificaciones y catálogo ampliado. Consulta `CAMBIOS-V0.9.md`.
