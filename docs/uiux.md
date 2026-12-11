# Rama `uiux`: pulido visual ligero

Vuestro proyecto ya tiene una identidad muy cuidada (rojo, negro y blanco, Oswald + Roboto, DESIGN.md); esta rama solo añade unos pocos detalles de marca.

## Qué cambia y por qué

- **Inicio de sesión con panel de marca**: en pantallas grandes, junto al formulario aparece un panel oscuro con el coche de la portada, tres ventajas del servicio y la franja de seguridad. Es la primera pantalla de la demo y ahora se ve tan cuidada como la portada. En móvil, solo el formulario.
- **Filete rojo sobre la cabecera** y **franja de bandera a cuadros en el pie**: refuerzan el aire de competición en todas las pantallas.
- **Tablas**: más margen en la primera y la última columna, grupos de acciones sin saltos de línea y un filete rojo a la izquierda de la fila bajo el ratón.

Todo funciona igual en modo oscuro y no se ha tocado ningún controlador, modelo ni script.

## Archivos tocados

- `wwwroot/css/uiux.css` (nuevo, se carga después de `site.css`)
- `Views/Shared/_Layout.cshtml` (una línea: el enlace a `uiux.css`)
- `Views/Account/Login.cshtml` (panel de marca añadido antes del formulario)
- `docs/uiux.md`

## Cómo usarla

La rama es opcional: podéis fusionarla o ignorarla. Para fusionarla:

```bash
git checkout main && git pull && git merge origin/uiux
```
