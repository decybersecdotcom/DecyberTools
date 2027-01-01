# Decyber Tools

Gestor visual de WinGet con tweaks reversibles y herramientas de mantenimiento para Windows 11, con tema claro y oscuro.

## Tres formas de usarlo

| | Para quién | Se actualiza |
|---|---|---|
| **1. Instalador** | Uso habitual en tu equipo | Sola, con un botón |
| **2. ZIP portable** | Llevarlo en un USB o no instalar nada | Descargando el ZIP nuevo |
| **3. Lanzador de PowerShell** | Abrirlo en cualquier PC con una línea | Siempre abre la última versión |

### 1. Instalador

1. Descarga `WinGetbydecybersec-setup.exe` desde [Releases](https://github.com/decybersecdotcom/DecyberTools/releases/latest).
2. Ábrelo y acepta el permiso de administrador. Como aún no lleva firma digital, Windows puede avisar: pulsa **Más información** y **Ejecutar de todas formas**.
3. Abre Decyber Tools desde el menú Inicio.

### 2. ZIP portable

Descarga `WinGetbydecybersec-portable.zip` desde [Releases](https://github.com/decybersecdotcom/DecyberTools/releases/latest), extráelo entero y abre `DecyberTools.exe`.

### 3. Lanzador de PowerShell

Abre PowerShell o Terminal, pega esta línea y pulsa Intro:

```powershell
irm https://raw.githubusercontent.com/decybersecdotcom/DecyberTools/main/run.ps1 | iex
```

Descarga el ZIP portable de la última versión publicada, comprueba que su SHA-256 es el publicado y lo abre. No instala la aplicación ni pide administrador. Guarda la copia en `%LOCALAPPDATA%\DecyberTools\portable` para no descargarla cada vez; para quitarla, borra esa carpeta. Puedes leer antes lo que hace en [`run.ps1`](run.ps1).

En los tres casos hace falta .NET Desktop Runtime 10: si no está, la aplicación ofrece instalarlo.

El historial de cambios está en `CAMBIOS.md`.

## Novedades principales

- Secciones: Inicio, Actualizaciones, Instalar, Instaladas, Tweaks, Rendimiento, Reparar, Actividad y Ajustes.
- Catálogo agrupado por categorías, con el icono original de cada programa.
- 183 tweaks organizados por categorías: Privacidad, Telemetría, Anuncios, Explorador, Inicio, Barra de tareas, Ratón y teclado, Edge, Gaming, Rendimiento, Windows Update, Red, IA/Copilot/Recall, Permisos y Sistema. Cada uno enseña qué valor cambia.
- Aplicaciones que vienen con Windows, señaladas como prescindibles, opcionales o necesarias.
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
dist\DecyberTools\DecyberTools.exe
```

## Nota importante sobre Tweaks

Los ajustes de usuario se aplican en HKCU. Los ajustes de equipo (HKLM) solicitan UAC. Antes de aplicar por primera vez un tweak se guarda el valor original en el perfil local de Decyber Tools para permitir su restauración. Los que ya estaban activados antes no tienen copia: al desactivarlos se pone el valor normal de Windows, y se avisa antes.

Los ajustes marcados como **Avanzado** no se incluyen automáticamente en los perfiles recomendados.


## Sobre los tweaks
- Catálogo de **159 tweaks** (la lista anterior de 200 incluía 41 repetidos).
- Los ajustes avanzados pueden depender de la edición/build de Windows 11; la interfaz los marca por nivel de riesgo.
- Antes de aplicar cambios masivos se recomienda crear un punto de restauración.

## Otras funciones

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

Salida: `dist\DecyberTools\DecyberTools.exe`

### Generar Setup.exe

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\GENERAR-INSTALADOR.ps1
```

Si Inno Setup no está instalado, el script intenta instalarlo con WinGet. La salida será `installer\WinGetbydecybersec-setup.exe`.


## Publicación segura
Incluye install.ps1, firma Authenticode, SHA-256, PREPARAR-RELEASE.ps1 y workflow de GitHub Actions. Consulta PUBLICACION-SEGURA.md.

## Más

Modo oscuro, cola de operaciones, actualizaciones ignorables, detalles de paquetes, notificaciones y catálogo ampliado. Consulta `CAMBIOS.md`.
