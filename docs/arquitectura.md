# Arquitectura

TALLER .NET es una aplicación web ASP.NET Core MVC con vistas Razor. Los controladores reciben solicitudes, coordinan servicios y acceso a datos, y devuelven vistas o redirecciones.

Documentos relacionados: [Primeros pasos](primeros-pasos.md) · [Base de datos](base-de-datos-y-migraciones.md) · [Controladores y vistas](controladores-y-vistas.md).

## Estructura

| Carpeta | Responsabilidad |
|---|---|
| `Authorization/` | Nombres de políticas, operaciones del taller y manejadores de autorización por recurso (handlers). |
| `Controllers/` | Acciones MVC y respuestas HTTP. |
| `Models/` | Entidades de Identity y del dominio, enums y nombres de roles. |
| `ViewModels/` | Datos de formularios y páginas, agrupados por funcionalidad. |
| `Services/` | Operaciones de usuario, almacenamiento de imágenes (avatares y vehículos), facturas, consultas del inicio, hora y horario del taller, y [observabilidad](observabilidad.md). |
| `Filters/` | Conversión de los conflictos al guardar en avisos. |
| `Localization/` | Mensajes en español de Identity y de la validación de formularios. |
| `Data/` | `ApplicationDbContext` e inicialización de la base y datos demo. |
| `Utilities/` | Datos del usuario autenticado, textos de estados y trabajos, consultas compartidas, QR de 2FA y confirmación de reparaciones cerradas. |
| `Views/` | Vistas Razor organizadas por controlador y recursos compartidos. |
| `wwwroot/` | CSS, JavaScript, imágenes, librerías locales y subidas (`uploads/avatars`, `uploads/vehicles`). |
| `tests/G3AspNet.Tests/` | Pruebas unitarias y de integración. |

## Solicitud HTTP y canalización

```mermaid
flowchart LR
    Browser["Navegador"] --> Status["Páginas de estado 4xx/5xx"]
    Status --> Redirect["Redirección HTTPS"]
    Redirect --> Static{"¿Archivo estático?"}
    Static -->|Sí| Assets["wwwroot"]
    Static -->|No| Routing["Routing"]
    Routing --> Authentication["Autenticación"]
    Authentication --> Authorization["Autorización"]
    Authorization --> Limiter["Límite de peticiones"]
    Limiter --> Controller["Controlador (ruta MVC convencional)"]
    Controller --> Resource["Autorización por recurso"]
    Resource --> Services["Servicios / EF Core"]
    Services --> DB["SQLite o PostgreSQL"]
    Controller --> Razor["Vista Razor"]
    Razor --> Response["Respuesta HTTP"]
    Assets --> Response
```

- Fuera de `Development`, la canalización (pipeline) añade el manejador de excepciones (`/Home/Error`) y HSTS (HTTP Strict Transport Security), que obliga al navegador a usar HTTPS.
- `UseStatusCodePagesWithReExecute` completa las respuestas 4xx y 5xx sin contenido con `/Home/ErrorStatus/{código}`.
- Un filtro global antifalsificación (antiforgery) protege los formularios POST.
- La política por defecto (`FallbackPolicy`) exige sesión iniciada. Las páginas públicas se marcan con `[AllowAnonymous]`.

Los controladores se enrutan con el patrón convencional:

```text
{controller=Home}/{action=Index}/{id?}
```

## Inyección de dependencias

- `ApplicationDbContext` se comparte dentro de la petición y usa el proveedor seleccionado en `Database:Provider`.
- ASP.NET Core Identity usa `ApplicationDbContext` para persistir usuarios y roles.
- `VehicleAuthorizationHandler`, `RepairAuthorizationHandler` y `RepairPartAuthorizationHandler` son scoped.
- `UserService` es scoped.
- `ImageStorage` es singleton y recibe opciones desde la sección `FileUploads:Images`. Cada imagen subida se escribe en `wwwroot/uploads` y en la tabla `StoredImages`; si el archivo falta en disco (Cloud Run lo borra al reiniciar), la ruta `/uploads/{carpeta}/{archivo}` la sirve desde la base y la vuelve a copiar en disco. Al subir una imagen se crea también su miniatura (`<nombre>.thumb.webp`, 320 px como máximo, con `ImageThumbnailer` y SkiaSharp); si una imagen anterior no la tiene, se genera la primera vez que se pide. Los listados, el panel y los avatares usan la miniatura; el detalle del vehículo, la foto original.
- `ImageStorageOptions`, `FormOptions`, el limitador de peticiones y las políticas `GestionTaller` y `SoloAdmin` se configuran al iniciar la aplicación.

La autorización se explica en [Autenticación y roles](autenticacion-y-roles.md).

El detalle de entidades, cardinalidades y borrado está en [Modelo de datos](diagrama-er.md); la estructura de `Program.cs` y la política de datos están en [Base de datos y migraciones](base-de-datos-y-migraciones.md).
