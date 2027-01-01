# Cambios

La V0.9 fue el primer paquete con el nombre Decyber Tools. La numeración continúa la de las versiones V3.x.

## 4.0.2

- Los tweaks que ya estaban activados antes de usar Decyber Tools también se pueden desactivar: se pone el valor normal de Windows y se avisa antes.
- "Desactivar animaciones" no llegaba a aplicarse nunca: escribía el valor con otro tipo de dato.

## 4.0.1

- El lanzador abre la aplicación con permisos normales aunque se use desde un PowerShell de administrador. Con esos permisos, WinGet podía fallar al instalar programas portables como Rufus o Ventoy.
- Al fallar una instalación o una actualización se explica el motivo, también en Actividad.
- Si WinGet se atasca en una consulta, la aplicación ya no se queda esperando para siempre: la corta y lo intenta otra vez.
- Después de actualizar se comprueba la versión. Si no ha cambiado, lo dice y ofrece repetir con las ventanas del instalador a la vista.

## 4.0: rediseño

### Aspecto
- Tema Fluent de .NET 10: claro, oscuro o igual que Windows, con el color de acento del sistema.
- De 12 pestañas a 9 secciones agrupadas. Cola e Historial pasan a Actividad; Mejoras y Optimización, a Rendimiento; Ayuda, a Ajustes.
- Inicio muestra datos reales del equipo en lugar de textos fijos.
- Los tweaks usan interruptores. Los cambios quedan pendientes hasta pulsar Aplicar, también para restaurar.
- Al elegir un pack en Instalar se ven solo sus programas; "Todo" vuelve al catálogo completo.
- Diálogos propios en lugar de los de Windows clásico.

### Instalaciones y actualizaciones
- Un panel, visible desde cualquier sección, muestra el programa actual, la fase, el porcentaje de descarga y el tiempo.
- Los instaladores siguientes se descargan mientras se instala el actual. Se comprueba su hash, y WinGet lo vuelve a comprobar antes de instalar. Si no se puede adelantar uno, lo descarga WinGet y no hay porcentaje.
- Aviso cuando pasan 90 segundos sin señales de avance.
- "Parar después de esta" termina el programa en curso y no sigue con el resto.
- La aplicación avisa si se intenta cerrar con una operación a medias.

### Errores corregidos
- Aplicar varios tweaks de equipo pedía permiso de administrador una vez por cada uno. Ahora, una sola vez.
- El resultado de un tweak se comprueba releyendo el Registro.
- Los cambios de equipo se hacían con un script temporal que otro programa podía modificar antes de ejecutarse como administrador. Ahora la aplicación se relanza elevada y solo acepta los valores de su lista.
- 41 tweaks repetidos hacían que restaurar pudiera dejar el valor ya modificado. Los perfiles y favoritos antiguos siguen funcionando.
- RSS, RSC y ECN aparecían como "No detectado" en Windows en español.
- Los perfiles de red "Gaming" y "10 Gb" ejecutaban lo mismo que "Recomendado". Se han quitado.
- Las tablas de WinGet se leían mal con celdas vacías, nombres largos o ID con espacios.
- Desinstalar programas que no proceden de WinGet fallaba siempre.
- Las columnas Versión del catálogo y de la búsqueda salían vacías.
- Reiniciar Explorer lo dejaba abierto con permisos de administrador.
- Crear un punto de restauración decía "creado" aunque Windows no creara ninguno (solo admite uno cada 24 horas). Si la Protección del sistema está desactivada, ahora ofrece activarla.
- "Desactivar personalización de escritura", "Bloquear AutoRun" y "Escanear adjuntos" fallaban siempre: escriben en directivas que solo puede cambiar un administrador y no lo pedían.
- Al arrancar se comprueba .NET Desktop Runtime 10. Si falta, se ofrece instalarlo con porcentaje y después se abre la aplicación. Si falta WinGet, se ofrece abrir su página en Microsoft Store.
- 14 programas del catálogo ya no existían con ese identificador en WinGet: seis se han corregido, cuatro se instalan desde Microsoft Store (MusicBee, Avast, AVG y Avira) y cuatro enlazan a su web oficial (FileZilla, Eclipse IDE, Spybot y CDBurnerXP).
- La aplicación busca en GitHub versiones nuevas de sí misma, las descarga y se actualiza con un botón. Se puede desactivar en Ajustes.
- Packs: nuevo "Seguridad", y "Redes" y "Multimedia" ampliados.
- Desinstalar: si el programa está abierto ofrece cerrarlo, si WinGet falla ofrece su propio desinstalador y avisa cuando sigue instalado. También al actualizar programas que cambian de tipo de instalador, como Proton Pass.
- Categoría y pack "Proton": Mail, VPN, Pass, Authenticator, Drive y Meet. Mail Bridge y Lumo están en la categoría.
- Cortafuegos en el catálogo: Portmaster, simplewall, TinyWall (web oficial) y acceso al de Windows. El pack los muestra sin marcarlos, porque conviene usar solo uno.
- Cada programa muestra su icono original, en el catálogo, en Instaladas y en Actualizaciones. La letra queda solo para los que no tienen.
- El catálogo se ve agrupado por categorías.
- Instaladas: filtros "Vienen con Windows" y "Prescindibles", con una nota de para qué sirve cada una. Las necesarias, como la Store, WinGet o Seguridad de Windows, no se pueden desinstalar desde aquí.
- 24 tweaks nuevos: IA de Paint, Bloc de notas, Office, Edge y Chrome; extras de Brave; menú clásico del botón derecho; Galería e Inicio del Explorador; barra de tareas sin agrupar; aceleración del ratón; teclas especiales, y otros.
- Cada tweak enseña qué valor del Registro cambia, el actual y el original. Si hace falta reiniciar el Explorador, se ofrece al terminar.
- Lanzador `run.ps1`: abre la última versión con una línea de PowerShell, sin instalarla.
- Instaladas se quedaba vacía si se entraba mientras la aplicación buscaba actualizaciones al arrancar.

## V0.9 (primer paquete público)

Primer paquete con el nuevo nombre público.

- Producto: Decyber Tools
- Windows Management & Optimization Suite
- Autor: Decybersec
- Web: decybersec.com
- GitHub: decybersecdotcom/DecyberTools

Mejoras Windows / TCP-IP ahora muestra por ajuste:
qué hace, valor actual, recomendado, estado y riesgo.

Incluye Auto-Tuning, RSS, RSC, ECN, MTU, DNS y Nagle/TCPNoDelay.

## V3.6.2

Basada en pruebas reales de V3.6.1.

- Epic Online Services:
  - detecta 1603 aunque WinGet lo encapsule en 0x8A150030;
  - reintenta la desinstalación con UAC.
- PuTTY:
  - si el upgrade falla al desinstalar la versión anterior con 1603,
    ofrece recuperación mediante desinstalación + instalación.
- Proton Pass:
  - 4294967295 / 0xFFFFFFFF se identifica como fallo del desinstalador propietario;
  - no se fuerza una retirada automática potencialmente destructiva;
  - el estado pasa a `Requiere desinstalación manual`.
- Tras fallos, se vuelve a comprobar si la aplicación sigue instalada.
- Nuevos estados:
  - Requiere reparación
  - Instalado · actualización pendiente
  - Instalado · migración pendiente
  - Requiere desinstalación manual
  - Intervención manual

Se mantienen Claude/WSL con reintento UAC y la migración que ya funciona para VeraCrypt.

## V3.6.1

Correcciones a partir del log real de V3.5.1:
- 0x80073D28: reintento de actualización con UAC.
- Cambio de tecnología de instalador: migración confirmada por el usuario.
- Cancelación UAC: estado Cancelado.
- Parser: no acepta cabeceras como Nombre/Id.
- Tweaks HKCU: precomprobación de acceso antes de aplicar.
- Mantiene Mejoras Windows de V3.6.

## V3.6

Nueva pestaña separada de Tweaks.

Módulos iniciales:
- Red / TCP-IP avanzado.
- SSD / NVMe.
- CPU / Energía.
- Inicio de Windows.

Incluye diagnóstico real mediante herramientas de Windows y perfiles conservadores.
La filosofía es: Analizar → Explicar → Recomendar → Aplicar.

## V3.5.1

Corrección de compilación:

El archivo `.csproj` contenía un `&` sin escapar en:

`Windows Package Manager & Tweaking Utility`

Al ser XML, debe escribirse como:

`Windows Package Manager &amp; Tweaking Utility`

El proyecto ha sido validado como XML correcto.

## V3.5

- Se elimina el modo oscuro y el selector de apariencia.
- Interfaz fija en tema claro.
- Se añade Ayuda / Acerca de.
- Firma pública: Decybersec.
- Metadatos del ejecutable:
  - Product: Decyber Tools
  - Company / Author: Decybersec
  - Copyright: © 2026 Decybersec
  - Description: Windows Package Manager & Tweaking Utility
- Se mantiene el rediseño con navegación lateral de V3.4.

## V3.4

- Navegación principal lateral.
- Modo oscuro con grises neutros, no negro puro.
- Filas uniformes sin zebra-striping agresivo.
- Separadores más sutiles.
- Más espacio vertical en tablas.
- Menos ruido visual.
- Se mantiene intacto el motor funcional de V3.3.3.

## V3.3.3

Corrige el fallo de inicio del selector de tema:

`No se puede establecer una propiedad en el objeto '#FFFBFDFF' porque está en un estado de solo lectura.`

Los `SolidColorBrush` procedentes de recursos XAML pueden estar congelados (`Freezable`).
La aplicación ya no intenta cambiar `brush.Color`; sustituye el recurso por un nuevo
`SolidColorBrush`, permitiendo aplicar Claro / Oscuro / Seguir Windows sin modificar
objetos de solo lectura.

## V3.3.2

### Corrección de compilación

Se elimina la dependencia global de `System.Windows.Forms` que se añadió para el icono de bandeja.

Esa dependencia provocaba ambigüedad con numerosos tipos de WPF:

- Application
- MessageBox
- KeyEventArgs
- CheckBox
- TextBox
- Button
- FontFamily
- Brush
- Color
- ColorConverter
- SaveFileDialog
- OpenFileDialog

La aplicación vuelve a ser 100% WPF.

### Se mantienen

- Modo Claro / Oscuro / Seguir Windows.
- Cola de operaciones.
- Pausa y cancelación de pendientes.
- Ignorar una versión o una aplicación.
- Detalles con `winget show`.
- Catálogo ampliado.
- 200 tweaks.
- Publicación GitHub / Setup.

Las notificaciones quedan temporalmente como avisos internos hasta implementar una bandeja nativa sin contaminar el espacio de nombres WPF.

## V3.3

### Aplicaciones añadidas/aseguradas
- Files (`FilesCommunity.Files`)
- LocalSend (`LocalSend.LocalSend`)
- Ditto (`Ditto.Ditto`)
- Bitwarden (`Bitwarden.Bitwarden`)
- CrystalDiskInfo (`CrystalDewWorld.CrystalDiskInfo`)
- FxSound (`fxsound.fxsound`)
- PowerToys, Everything, 7-Zip, VLC, ShareX, Paint.NET, WizTree y SumatraPDF continúan en catálogo.

### UX / UniGetUI
- Cola visible y secuencial para instalaciones y actualizaciones.
- Pausar/reanudar antes de la siguiente operación.
- Cancelar operaciones pendientes.
- Menú derecho en Actualizaciones:
  - Ver detalles con `winget show`.
  - Ignorar una versión.
  - Ignorar todas las actualizaciones de una aplicación.
- Lista de ignorados persistente y restaurable desde Ajustes.
- Notificaciones de actualizaciones mediante icono de bandeja.

### Apariencia
- Claro.
- Oscuro.
- Seguir configuración de Windows.
- Preferencia persistente.

La pausa/cancelación no mata un instalador que ya esté ejecutándose; afecta a la siguiente operación de la cola.

## V3.2.1

- Desinstalación en contexto de usuario primero.
- UAC solo en errores concretos de permisos (5, 740, 1603).
- Código WinGet `0x8A15007D` traducido y sin reintento elevado.
- `TurnOffWindowsCopilot` marcado como **Obsoleto** y no se aplica automáticamente.
- Acceso denegado al Registro se muestra como **Bloqueado**.
- Los presets solo seleccionan tweaks con estado **Sin aplicar**.
