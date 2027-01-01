# V0.9

Corrige el fallo de inicio del selector de tema:

`No se puede establecer una propiedad en el objeto '#FFFBFDFF' porque está en un estado de solo lectura.`

Los `SolidColorBrush` procedentes de recursos XAML pueden estar congelados (`Freezable`).
La aplicación ya no intenta cambiar `brush.Color`; sustituye el recurso por un nuevo
`SolidColorBrush`, permitiendo aplicar Claro / Oscuro / Seguir Windows sin modificar
objetos de solo lectura.
