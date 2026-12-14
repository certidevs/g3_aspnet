# Pulido visual (rama `uiux`)

Registro de los retoques visuales fusionados en `main` con la pull request #40. Añaden detalles de marca sin cambiar la identidad descrita en el [sistema de diseño](../DESIGN.md).

## Qué cambia y por qué

- **Inicio de sesión con panel de marca:** en pantallas grandes, junto al formulario aparece un panel oscuro con el coche de la portada, tres ventajas del servicio y la franja de seguridad. Es la primera pantalla de la demo y ahora está a la altura de la portada. En el móvil solo se muestra el formulario.
- **Filete rojo sobre la cabecera** y **franja de bandera a cuadros en el pie:** refuerzan el aire de competición en todas las pantallas.
- **Tablas:** más margen en la primera y la última columna, grupos de acciones sin saltos de línea y un filete rojo a la izquierda de la fila bajo el ratón.

Todo funciona igual en modo oscuro. No se modificó ningún controlador, modelo ni script.

## Archivos afectados

- `wwwroot/css/uiux.css` (nuevo, se carga después de `site.css`).
- `Views/Shared/_Layout.cshtml` (el enlace a `uiux.css`).
- `Views/Account/Login.cshtml` (panel de marca antes del formulario).
