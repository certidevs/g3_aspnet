# Controladores y vistas

El proyecto sigue el patrón MVC: cada controlador agrupa acciones HTTP y sus vistas Razor homónimas se encuentran en `Views/<Controlador>/`.

Documentos relacionados: [Arquitectura](arquitectura.md) · [Autenticación y roles](autenticacion-y-roles.md) · [Guía funcional](guia-funcional.md).

## Controladores

| Controlador | Acciones principales | Función |
|---|---|---|
| `HomeController` | `Index`, `Error`, `ErrorStatus` | Portada pública, inicio por rol (`Dashboard`, con las consultas en `DashboardService`) y páginas de error. |
| `AccountController` | `Login`, `LoginWith2fa`, `Register`, `Logout`, `AccessDenied` | Sesión, 2FA, registro y acceso denegado. |
| `ProfileController` | `Index`, `Edit`, `ChangePassword`, `TwoFactor`, `EnableTwoFactor`, `DisableTwoFactor` | Perfil propio y 2FA. |
| `UsersController` | `Index`, `Create`, `Details`, `Edit`, `Delete` | Administración de cuentas y roles. |
| `VehicleController` | `Index`, `Details`, `Create`, `Edit`, `Save`, `ConfirmDelete`, `Delete` | Gestión de vehículos. |
| `RepairsController` | `Index`, `Details`, `Create`, `Edit`, `Delete`, `Start`, `WaitForParts`, `Complete`, `Deliver`, `AddPart`, `RemovePart`, `Invoice` | Reparaciones, cambios de estado y piezas. Los cambios de estado admiten un `returnUrl` local para volver al inicio. `Index` admite los filtros `open=true` (abiertas) y `status` (por estado), siempre dentro de lo que puede ver la cuenta. `Deliver` registra `DeliveredAt`. |
| `RepairPartsController` | `Index`, `Details`, `Create`, `Edit`, `Delete` | Líneas de piezas usadas. |
| `SparePartsController` | `Index`, `Details`, `Create`, `Edit`, `Save`, `Delete`, `Restock` | Catálogo de recambios, solo para `Admin` y `Mechanic`. `Index` admite `lowStock=true` y `Restock` suma unidades al stock. |
| `LegalController` | `AvisoLegal`, `Privacidad`, `Cookies` | Páginas legales públicas, enlazadas desde el pie. |

Las políticas y la autorización por recurso se detallan en [Autenticación y roles](autenticacion-y-roles.md). El módulo de reparaciones tiene su propia [documentación técnica](documentacion-tecnica-reparaciones.md).

## Vistas Razor

`Views/` contiene vistas agrupadas por controlador. `Views/_ViewStart.cshtml` asigna `_Layout`; `_ViewImports.cshtml` importa modelos, servicios y Tag Helpers. Los formularios de alta y edición del taller comparten una vista `Form.cshtml`.

`Views/Shared/` contiene:

| Vista | Uso |
|---|---|
| `_Layout.cshtml` | Navegación según el rol, usuario autenticado, mensajes de `TempData` y pie de página con el estilo de la barra superior. |
| `Error.cshtml`, `_ErrorPage.cshtml` | Páginas de error. |
| `_ClosedRepairConfirmation.cshtml` | Casilla de confirmación para modificar una reparación cerrada. |
| `_PasswordRequirements.cshtml` | Requisitos de contraseña en el registro. |
| `_ValidationScriptsPartial.cshtml` | Validación en el cliente. |
| `_StatusBadge.cshtml` | Etiqueta de estado de una reparación; texto y color salen de `RepairStatusExtensions`. |
| `_VehicleTag.cshtml` | Matrícula con aspecto de placa, marca y modelo. |
| `_Schedule.cshtml` | Horario con el día de hoy y si el taller está abierto. |

## Frontend

Los recursos se sirven desde `wwwroot/`:

- AdminLTE 4.10.4 (incluye el CSS de Bootstrap), el JavaScript de Bootstrap 5.3.8, Chart.js 4.6.2, jQuery 3.7.1, jQuery Validation 1.21.0 y Unobtrusive Validation 4.0.0, en `wwwroot/lib/`.
- Font Awesome 6.7.2, en `wwwroot/lib/font-awesome/`.
- Estilos propios en `wwwroot/css/site.css` y `wwwroot/css/uiux.css` (retoques de marca, ver [Pulido visual](uiux.md)), y JavaScript en `wwwroot/js/site.js`; `dashboard.js` dibuja el gráfico del inicio de administración.
- Imágenes de la aplicación e ilustraciones de error en `wwwroot/images/`; las imágenes subidas se guardan bajo `wwwroot/uploads/avatars/` y `wwwroot/uploads/vehicles/`.
- Las tipografías Oswald y Roboto se cargan desde Google Fonts.

El tema claro/oscuro usa el atributo de tema de Bootstrap y guarda la preferencia en el almacenamiento local del navegador.

## Respuestas fuera de las vistas Razor

| Petición | Acceso y respuesta |
|---|---|
| `GET /health/live` | Pública. Comprueba que el proceso responde. |
| `GET /health/ready` | Pública. Comprueba la conectividad de EF Core. Una comprobación no saludable devuelve 503. |
| `GET /Repairs/Invoice/{id}` | Requiere sesión y permiso de lectura sobre la reparación. Devuelve un archivo PDF si está cerrada. Una reparación abierta redirige al detalle con un aviso. Un identificador inexistente devuelve 404. |

Estas rutas se pueden contrastar en [Program.cs](../Program.cs) y en [RepairsController](../Controllers/RepairsController.cs).
