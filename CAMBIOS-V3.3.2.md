# Decyber Tools V0.9

## Corrección de compilación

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

## Se mantienen

- Modo Claro / Oscuro / Seguir Windows.
- Cola de operaciones.
- Pausa y cancelación de pendientes.
- Ignorar una versión o una aplicación.
- Detalles con `winget show`.
- Catálogo ampliado.
- 200 tweaks.
- Publicación GitHub / Setup.

Las notificaciones quedan temporalmente como avisos internos hasta implementar una bandeja nativa sin contaminar el espacio de nombres WPF.
