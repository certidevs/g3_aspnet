# Informe histórico del 16 de noviembre de 2026: ASP.NET Core Identity y roles

Fecha de revisión: 16 de noviembre de 2026.

**Archivo histórico.** Las conclusiones, los permisos y las carencias que se enumeran a continuación corresponden a la revisión de esa fecha. Para trabajar con la aplicación actual, consulta [Autenticación y roles](autenticacion-y-roles.md) y [Pruebas e integración continua](testing-y-ci.md).

Documentos relacionados: [Autenticación y roles (resumen)](autenticacion-y-roles.md) · [Guía funcional](guia-funcional.md) · [Arquitectura](arquitectura.md) · [Base de datos](base-de-datos-y-migraciones.md) · [Demostración](demo.md).

Este informe describe cómo está montada la autenticación, cómo se definen y asignan los roles, dónde se aplican y qué huecos deja el código respecto al modelo de negocio del taller. Refleja el comportamiento observado, no una propuesta de diseño productivo.

## 1. Conclusión

La aplicación usa **ASP.NET Core Identity** con persistencia en EF Core/SQLite, **sesión por cookie** y **cuatro roles** (`Admin`, `Mechanic`, `Customer`, `User`) almacenados en las tablas estándar de Identity (`IdentityRole` + `AspNetUserRoles`).

No hay políticas de autorización (`AddAuthorization`, handlers, claims propios de permiso). El control se reparte en tres sitios:

1. Atributos `[Authorize]` / `[Authorize(Roles = ...)]` en controladores.
2. Comprobaciones `User.IsInRole(...)` dentro de consultas (visibilidad de vehículos y reparaciones).
3. `UserManager` / `RoleManager` en registro, administración de cuentas y carga de datos demo.

La autorización es **fuerte** en administración de usuarios y en la escritura de vehículos. Es **débil o nula** en reparaciones, piezas usadas y recambios: basta con estar autenticado (o, en recambios, ni siquiera eso). En la práctica se asume **un rol por cuenta**, aunque Identity permite varios.

## 2. Piezas y responsabilidades

| Pieza | Archivo | Función |
|---|---|---|
| Registro de Identity y cookie | `Program.cs` | `AddIdentity`, opciones de contraseña/bloqueo, cookie, `UseAuthentication`/`UseAuthorization` |
| Contexto | `Data/ApplicationDbContext.cs` | `IdentityDbContext<ApplicationUser>`: tablas Identity + dominio |
| Usuario de aplicación | `Models/ApplicationUser.cs` | Extiende `IdentityUser` (nombre visible, avatar, activo, relaciones) |
| Nombres de rol | `Models/RoleNames.cs` | Constantes `Admin`, `User`, `Customer`, `Mechanic` |
| Datos demo | `Data/DbInitializer.cs` | Crea roles, cuentas demo y datos del taller |
| Inicio de sesión, registro y cierre de sesión | `Controllers/AccountController.cs` | `UserManager` + `SignInManager` |
| Perfil | `Controllers/ProfileController.cs` | Datos propios y cambio de contraseña |
| Administración | `Controllers/UsersController.cs` + `Services/UserService.cs` | CRUD de cuentas y cambio de rol (solo `Admin`) |
| Id de sesión | `Utilities/ClaimsPrincipalExtensions.cs` | `ClaimTypes.NameIdentifier` |
| Navegación | `Views/Shared/_Layout.cshtml` | Enlace de administración solo si el usuario es `Admin` |

Paquete: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (alineado con EF Core 10). No hay UI de Identity scaffolding (`Identity.UI`); las vistas de cuenta son propias.

## 3. Arranque y canalización

`Program.cs` registra:

- `AddDbContext<ApplicationDbContext>` con SQLite (`DefaultConnection` → `App_Data/g3.db`).
- `AddIdentity<ApplicationUser, IdentityRole>(...)` + `AddEntityFrameworkStores<ApplicationDbContext>` + `AddDefaultTokenProviders()` (tokens de reset de contraseña, usados por el admin).
- `ConfigureApplicationCookie`.
- `UserService` como scoped.

Orden de la canalización (pipeline), relevante para la seguridad:

```text
HTTPS → estáticos → routing → autenticación → autorización → ruta MVC
```

Los POST quedan cubiertos por `AutoValidateAntiforgeryTokenAttribute` global.

Al arrancar se llama a `DbInitializer.InitializeAsync`. Ese inicializador **borra y recrea** la base (`EnsureDeleted` + `EnsureCreated`). No hay migraciones. Si `SeedData:Enabled` es `true` (valor por defecto en `appsettings.json`), se cargan roles, usuarios y datos demo.

## 4. Modelo de usuario

`ApplicationUser` hereda de `IdentityUser`. Identity aporta identificador, nombre de usuario, correo electrónico, hash de contraseña, sello de seguridad, bloqueo y las relaciones con roles. La aplicación añade:

| Campo | Propósito |
|---|---|
| `DisplayName` | Nombre en la interfaz (hasta 100 caracteres) |
| `AvatarFileName` | Fichero en `wwwroot/uploads/avatars` |
| `CreatedAt` | Alta, UTC, obligatorio |
| `IsActive` | Baja lógica: no borra la cuenta ni el historial |
| `Vehicles` | Vehículos cuyo `OwnerId` apunta a esta cuenta (rol `Customer`) |
| `AssignedRepairs` | Reparaciones cuyo `MechanicId` apunta a esta cuenta (rol `Mechanic`) |

El **rol no es una columna** de `ApplicationUser`. Se consulta con `UserManager.GetRolesAsync` o con `User.IsInRole` (claims de la cookie).

`UserService` y los listados administrativos tratan el rol como **uno solo**: toman `roles.FirstOrDefault() ?? RoleNames.User`. Al editar, si la lista de roles no es exactamente `{nuevoRol}`, se quitan todos y se asigna el elegido.

Relaciones de dominio (borrado `Restrict`): no se elimina una cuenta que tenga vehículos u órdenes de reparación asignadas. Eso limita el `DeleteAsync` de Identity cuando hay historial.

## 5. Configuración de Identity

Opciones en `AddIdentity`:

| Área | Valor |
|---|---|
| Correo electrónico | Único (`RequireUniqueEmail`) |
| Contraseña | Mínimo 8 caracteres, un dígito y un carácter no alfanumérico; no exige mayúscula ni minúscula |
| Bloqueo | Activo para cuentas nuevas; 5 fallos; 10 minutos |

El inicio de sesión usa `PasswordSignInAsync(..., lockoutOnFailure: true)`. Si Identity marca `IsLockedOut`, la vista muestra un mensaje de bloqueo temporal.

No hay confirmación real del correo electrónico (`EmailConfirmed = true` al crear). No hay 2FA, recuperación pública de contraseña ni proveedores externos.

## 6. Cookie y revalidación de sesión

```csharp
// Program.cs (fragmento del 16 de noviembre de 2026)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/accessdenied";
    options.Cookie.Name = "G3AspNet.Auth";
    options.SlidingExpiration = true;
    options.Events.OnValidatePrincipal = async context =>
    {
        // ...
        var user = await userManager.GetUserAsync(context.Principal);
        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
        }
    };
});
```

Efectos:

- Ruta no autenticada protegida → redirección al inicio de sesión (con `returnUrl` local).
- Autenticado sin el rol exigido → `/account/accessdenied`.
- Cuenta borrada o `IsActive = false` → el principal se rechaza aunque la cookie siga en el navegador.
- `SlidingExpiration`: la cookie se renueva con el uso.

`returnUrl` se valida con `Url.IsLocalUrl` para evitar redirecciones abiertas.

## 7. Roles

Definidos en `RoleNames` para no repetir literales:

| Constante | Valor persistido | Intención de negocio |
|---|---|---|
| `Admin` | `Admin` | Cuentas y, de facto, todo el taller |
| `Mechanic` | `Mechanic` | Personal: vehículos (escritura) y asignación a reparaciones |
| `Customer` | `Customer` | Propietario de vehículos; visibilidad restringida |
| `User` | `User` | Cuenta genérica; es el único rol del registro público |

Se crean con `RoleManager<IdentityRole>.CreateAsync(new IdentityRole(roleName))` si no existen. No hay jerarquía: un `Admin` no «incluye» a `Mechanic` salvo que el código lo trate explícitamente (en vehículos, `StaffRoles` es la concatenación `Admin,Mechanic`; en reparaciones, el filtro de cliente se anula si el usuario también es Admin o Mechanic).

No existen políticas con nombre (`Authorize(Policy = ...)`). Tampoco hay un enum de permisos.

## 8. Datos de demostración

Con `SeedData:Enabled`, `DbInitializer` crea los cuatro roles y cuentas de ejemplo. Los nombres de usuario están documentados en [Demostración](demo.md). Las contraseñas viven solo en el inicializador y no se reproducen aquí.

Cuentas de ejemplo:

- 1 administrador (`admin`)
- 1 usuario genérico (`user`)
- 3 clientes (`customer`, `customer2`, `customer3`)
- 3 mecánicos (`mechanic`, `mechanic2`, `mechanic3`)

Esas cuentas alimentan vehículos y reparaciones (el dueño es un `Customer`; el mecánico asignado es un `Mechanic`). Cada arranque recrea la base, así que los cambios de cuentas se pierden.

## 9. Flujos de cuenta

### 9.1 Inicio de sesión

`AccountController.Login` (GET/POST, `[AllowAnonymous]`):

1. Valida el `LoginViewModel` (usuario y contraseña).
2. Resuelve la cuenta por nombre o por correo electrónico.
3. Si no existe o `IsActive` es falso, devuelve el mismo error genérico (no distingue «usuario desconocido» de «inactivo»).
4. `SignInManager.PasswordSignInAsync` con `RememberMe` y bloqueo.
5. Éxito → redirección local; bloqueo → mensaje específico; resto → error genérico.

El inicio de sesión **no** pide rol. El rol viaja en las claims de la cookie que Identity emite al firmar.

### 9.2 Registro público

GET carga `RegisterViewModel` y `CargarRoles`. POST:

1. Comprueba que `model.Rol` está en `RolesPermitidos`.
2. Crea `ApplicationUser` (`IsActive = true`, `EmailConfirmed = true`; `DisplayName` cae al username si viene vacío).
3. `CreateAsync` con la contraseña (política de Identity).
4. `AddToRoleAsync`; si el rol falla, **borra** el usuario recién creado.
5. `SignInAsync` no persistente y redirección a inicio.

`RolesPermitidos` es solo `RoleNames.User`. Hay una línea comentada `RoleNames.Mecanico` (nombre incorrecto; la constante real es `Mechanic`). `Admin` no está en esa lista, de modo que un POST manipulado con `Rol=Admin` se rechaza en servidor.

La vista `Views/Account/Register.cshtml` muestra un `<select>` de rol. Con la lista actual, la única opción útil es `User`. La guía funcional dice que el registro «no permite elegir otro»; el código sí muestra el desplegable, pero el servidor solo acepta `User`.

### 9.3 Cierre de sesión

POST autenticado `Logout` → `SignOutAsync` → inicio de sesión con `loggedOut=true`.

### 9.4 Perfil

`ProfileController` exige autenticación. Usa `User.GetRequiredUserId()` (claim `NameIdentifier`). El usuario edita nombre visible, correo electrónico y avatar, y puede cambiar la contraseña con `ChangePasswordAsync` (exige la actual). No puede cambiarse el rol ni `IsActive`.

### 9.5 Administración de usuarios

`UsersController` lleva `[Authorize(Roles = RoleNames.Admin)]` a nivel de clase. Todas las acciones (listar, crear, detalle, editar, borrar) pasan por `UserService`.

Reglas de `UserService`:

- Crear: el rol debe existir en `RoleManager`; si falla la asignación de rol o el avatar, se intenta borrar la cuenta.
- Editar: no puedes quitarte el rol `Admin` ni desactivar tu propia cuenta; reset de contraseña con token de Identity si el admin rellena `NewPassword`; sincronización a un único rol.
- Borrar: no puedes borrar tu propia cuenta; no se borra al último `Admin`; si Identity borra bien, se elimina el fichero de avatar.

Las vistas `Views/Users/Create.cshtml` y `Edit.cshtml` solo listan opciones `User` y `Admin`. `Customer` y `Mechanic` no aparecen en el formulario, aunque existen en Identity y el servicio aceptaría cualquier rol que `RoleExistsAsync` confirme. Resultado: un admin **no puede**, desde la UI actual, promocionar un `User` a `Customer` o `Mechanic` sin manipular el POST o usar los datos demo.

## 10. Autorización por área

### 10.1 Matriz observada

| Área | Autenticación | Roles en atributo | Filtro de datos |
|---|---|---|---|
| Inicio (`Home`) | No | — | — |
| Inicio de sesión, registro y acceso denegado | Anónimo | — | — |
| Cierre de sesión y perfil | Sí | Cualquiera autenticado | Solo la cuenta de la cookie |
| Usuarios | Sí | Solo `Admin` | Todas las cuentas |
| Vehículos: lectura | Sí | Cualquiera autenticado | `Customer` → solo `OwnerId` propio |
| Vehículos: Create/Edit/Save/Delete | Sí | `Admin` o `Mechanic` | Sin filtro extra de propietario |
| Reparaciones: Index/Details | Sí | Cualquiera autenticado | `Customer` (sin Admin/Mechanic) → vehículos propios |
| Reparaciones: Create/Edit/Delete/AddPart | Sí | Cualquiera autenticado | **Ninguno** |
| Piezas usadas (`RepairPartsController`) | Sí | Cualquiera autenticado | **Ninguno** |
| Recambios (`SparePartsController`) | **No** | — | Catálogo completo, también escritura |

`StaffRoles` en `VehicleController`:

```csharp
private const string StaffRoles = RoleNames.Admin + "," + RoleNames.Mechanic;
```

Identity interpreta esa cadena como «cualquiera de esos roles».

### 10.2 Visibilidad de vehículos

```csharp
if (User.IsInRole(RoleNames.Customer))
{
    vehicles = vehicles.Where(vehicle => vehicle.OwnerId == currentUserId);
}
```

Cualquier usuario con el rol `Customer` queda filtrado, **aunque** también tuviera `Admin` o `Mechanic`. El listado de reparaciones es más permisivo: el filtro de cliente se desactiva si hay rol Admin o Mechanic.

Un `User` (sin `Customer`) ve **todos** los vehículos. Un `Customer` no puede crearlos: las acciones de escritura exigen personal.

El desplegable de propietario en el alta/edición de vehículo se llena con `GetUsersInRoleAsync(Customer)`.

### 10.3 Reparaciones y piezas

`VisibleRepairs()` restringe Index y Details. Create, Edit, Delete y AddPart cargan `context.Repairs` sin ese filtro. Un cliente autenticado puede:

- abrir el formulario de alta y elegir cualquier vehículo y cualquier mecánico;
- editar o borrar una reparación ajena si conoce el id;
- añadir piezas y alterar stock.

`RepairPartsController` solo exige `[Authorize]`. `SparePartsController` es el ejemplo pedagógico del curso y **no** declara autorización: el catálogo y su CRUD son públicos.

Esto coincide con las notas de la [matriz funcional](guia-funcional.md#permisos-por-perfil). El comportamiento de «cliente solo consulta» está a medias: se cumple en listados de vehículos y en Index/Details de reparaciones, no en el resto del taller.

### 10.4 Interfaz

`_Layout.cshtml` inyecta `UserManager<ApplicationUser>` para pintar avatar y nombre. El menú de administración aparece solo con `User.IsInRole(RoleNames.Admin)`. El menú Taller (vehículos, reparaciones, piezas usadas, recambios) es visible para todos, autenticados o no; las rutas protegidas redirigen al inicio de sesión al pulsar.

## 11. Persistencia Identity

`ApplicationDbContext : IdentityDbContext<ApplicationUser>` llama a `base.OnModelCreating` y luego configura campos extra y relaciones de dominio. Identity crea, entre otras:

- `AspNetUsers` (`ApplicationUser`)
- `AspNetRoles` (`IdentityRole`)
- `AspNetUserRoles` (N:M usuario–rol)
- `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, `AspNetUserTokens`

No hay personalización de nombres de tabla ni de clave. La clave de usuario es `string` (GUID de Identity). `Vehicle.OwnerId` y `Repair.MechanicId` son esas mismas claves.

SQLite local; cada arranque recrea el fichero. No hay migración que preserve usuarios entre ejecuciones.

## 12. Diagrama de acceso

```mermaid
flowchart TD
    Req["Solicitud HTTP"] --> Authn{"¿Cookie G3AspNet.Auth?"}
    Authn -->|No| Anon{"¿Acción anónima?"}
    Anon -->|Sí| Run["Ejecutar"]
    Anon -->|No| Login["/account/login"]
    Authn -->|Sí| Active{"¿Usuario existe y IsActive?"}
    Active -->|No| Reject["Rechazo del principal"]
    Active -->|Sí| RoleAttr{"¿[Authorize Roles]?"}
    RoleAttr -->|Rol no coincide| Denied["/account/accessdenied"]
    RoleAttr -->|Sin Roles o rol válido| Data{"¿Filtro Customer?"}
    Data -->|Vehículos o Index/Details de reparaciones| Own["Solo datos propios"]
    Data -->|Resto de acciones autenticadas| All["Sin filtro de propietario"]
```

## 13. Pruebas

No hay pruebas de integración de Identity, ni de `[Authorize]`, ni de `UserService`. La única prueba cercana es `LoginViewModelTests`: valida anotaciones del view model de inicio de sesión y comprueba que no exige rol. El registro, la creación de roles y las reglas del último administrador no están cubiertos.

## 14. Inconsistencias y riesgos (ámbito académico)

1. **Registro vs documentación.** La guía dice que el registro asigna `User` sin elegir; el código muestra un desplegable limitado a `User` y valida en servidor.
2. **Admin UI incompleta.** Crear/editar usuario no ofrece `Customer` ni `Mechanic`, roles que el dominio necesita para dueños y mecánicos asignados.
3. **Un rol en UI, N en Identity.** Identity admite varios roles; la app los aplana al primero. Un usuario con `Customer` y `Admin` vería todos los vehículos filtrados como cliente y, a la vez, el panel de administración.
4. **Reparaciones y piezas.** Autenticación sin rol ni filtro de propietario en escritura: cualquier `User` o `Customer` puede mutar órdenes y stock.
5. **Recambios públicos.** CRUD sin iniciar sesión.
6. **Base recreada.** No hay continuidad de cuentas; `EnsureDeleted` hace inviable un despliegue serio con este inicializador.
7. **Cuentas demo.** Contraseñas fijas en código; `SeedData:Enabled` no se apaga solo fuera de Development.
8. **Sin políticas.** Cada controlador duplica reglas; no hay un único mapa de permisos ejecutable.
9. **Typo residual.** `RoleNames.Mecanico` comentado en registro.

Ninguno de estos puntos invalida el prototipo de clase; sí impiden tratar el modelo actual como autorización de producción.

## 15. Cómo encaja con el dominio del taller

Identity resuelve **quién entra**. Los roles resuelven **qué papel tiene**. El dominio usa esos papeles así:

- `Customer` ↔ `Vehicle.OwnerId`
- `Mechanic` ↔ `Repair.MechanicId`
- `Admin` ↔ gestión de cuentas
- `User` ↔ cuenta sin papel de taller

La autorización HTTP no está alineada del todo con esas relaciones: el papel se usa bien para sembrar datos y para filtrar lecturas de vehículos; se usa poco para proteger escrituras de reparaciones, piezas y almacén.

## 16. Mapa de archivos

```text
Program.cs
Models/ApplicationUser.cs
Models/RoleNames.cs
Data/ApplicationDbContext.cs
Data/DbInitializer.cs
Services/UserService.cs
Utilities/ClaimsPrincipalExtensions.cs
Controllers/AccountController.cs
Controllers/ProfileController.cs
Controllers/UsersController.cs
Controllers/VehicleController.cs
Controllers/RepairsController.cs
Controllers/RepairPartsController.cs
Controllers/SparePartsController.cs
Views/Account/*
Views/Users/Create.cshtml
Views/Users/Edit.cshtml
Views/Shared/_Layout.cshtml
ViewModels/Account/RegisterViewModel.cs
ViewModels/Users/CreateUserViewModel.cs
ViewModels/Users/EditUserViewModel.cs
appsettings.json                          # SeedData:Enabled
```

---

Este informe describe el código a 16 de noviembre de 2026. Si cambian atributos `[Authorize]`, el registro público o los datos demo, hay que actualizar también la [guía funcional](guia-funcional.md) y el resumen [autenticacion-y-roles.md](autenticacion-y-roles.md).
