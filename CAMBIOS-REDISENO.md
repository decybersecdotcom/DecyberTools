# Rediseño de la interfaz

## Aspecto
- Tema Fluent de .NET 10: claro, oscuro o igual que Windows, con el color de acento del sistema.
- De 12 pestañas a 9 secciones agrupadas. Cola e Historial pasan a Actividad; Mejoras y Optimización, a Rendimiento; Ayuda, a Ajustes.
- Inicio muestra datos reales del equipo en lugar de textos fijos.
- Los tweaks usan interruptores. Los cambios quedan pendientes hasta pulsar Aplicar, también para restaurar.
- Al elegir un pack en Instalar se ven solo sus programas; "Todo" vuelve al catálogo completo.
- Diálogos propios en lugar de los de Windows clásico.

## Instalaciones y actualizaciones
- Un panel, visible desde cualquier sección, muestra el programa actual, la fase, el porcentaje de descarga y el tiempo.
- Los instaladores siguientes se descargan mientras se instala el actual. Se comprueba su hash, y WinGet lo vuelve a comprobar antes de instalar. Si no se puede adelantar uno, lo descarga WinGet y no hay porcentaje.
- Aviso cuando pasan 90 segundos sin señales de avance.
- "Parar después de esta" termina el programa en curso y no sigue con el resto.
- La aplicación avisa si se intenta cerrar con una operación a medias.

## Errores corregidos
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
