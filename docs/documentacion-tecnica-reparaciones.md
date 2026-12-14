# Módulo de reparaciones

Cómo está implementada la gestión de reparaciones y de las piezas que consumen en TALLER .NET.

Documentos relacionados: [Guía funcional](guia-funcional.md) · [Autenticación y roles](autenticacion-y-roles.md) · [Modelo de datos](diagrama-er.md) · [Controladores y vistas](controladores-y-vistas.md).

## 1. Visión general

El módulo se apoya en cuatro decisiones:

- **View models en los formularios:** `RepairFormViewModel` evita exponer las entidades de la base en los formularios y protege contra la asignación masiva de campos (*overposting*, OWASP API3:2023).
- **Autorización en dos niveles:** políticas por rol (`GestionTaller`, `SoloAdmin`) y autorización por recurso (`IAuthorizationService` con handlers) según el usuario, el propietario del recurso y el estado de la reparación.
- **Estados controlados:** el estado de una reparación no se elige en un desplegable; cambia con acciones `POST` concretas que validan las reglas de negocio.
- **Stock coherente:** añadir o quitar piezas y eliminar una reparación abierta actualizan el stock de los recambios (`SpareParts`). Eliminar una reparación cerrada no lo modifica.

## 2. Arquitectura y modelo de datos

### 2.1. Capas del módulo

Así interactúan las vistas Razor, el controlador, la autorización y el contexto de EF Core en cada petición:

```mermaid
flowchart TB
    subgraph UI["Capa de presentación (vistas Razor)"]
        V1["Repairs/Index.cshtml"]
        V2["Repairs/Details.cshtml"]
        V3["Repairs/Form.cshtml"]
        V4["RepairParts/Index.cshtml"]
    end

    subgraph CTRL["Capa de control"]
        RC["RepairsController<br/>[Authorize]"]
        VM["RepairFormViewModel<br/>(DTO contra overposting)"]
    end

    subgraph AUTH["Capa de autorización"]
        POL["Políticas de rol<br/>(GestionTaller / SoloAdmin)"]
        SVC["IAuthorizationService"]
        RH["RepairAuthorizationHandler"]
        RPH["RepairPartAuthorizationHandler"]
    end

    subgraph DATA["Dominio y persistencia (EF Core)"]
        CTX["ApplicationDbContext"]
        UM["UserManager&lt;ApplicationUser&gt;"]
        DB[("Base de datos")]
    end

    UI -->|"HTTP GET / POST + AntiForgeryToken"| RC
    V3 <--> VM
    VM <--> RC
    RC --> POL
    RC --> SVC
    SVC --> RH
    SVC --> RPH
    RC --> CTX
    RC --> UM
    CTX --> DB
    UM --> DB
```

### 2.2. Modelo de datos

Las relaciones y los campos persistidos se describen en el [modelo de datos](diagrama-er.md). El coste total se calcula a partir de las horas, la tarifa y las líneas de piezas.

## 3. Ciclo de vida de una reparación

El estado (`RepairStatus`) cambia con los botones del detalle y lo valida `RepairsController`:

```mermaid
stateDiagram-v2
    [*] --> Pending : Create() [GestionTaller]

    Pending --> InProgress : Start() [GestionTaller + Update]
    InProgress --> WaitingParts : WaitForParts() [GestionTaller + Update]
    WaitingParts --> InProgress : Start() [GestionTaller + Update]

    InProgress --> Completed : Complete() requiere LaborHours > 0
    Completed --> Delivered : Deliver() [SoloAdmin]
    Delivered --> [*]

    note right of Completed
        Orden cerrada: el mecánico no la modifica.
        Admin solo con confirmación.
        Muestra aviso al cliente para recogida.
    end note
```

| Transición | Acción POST | Política / Permiso | Reglas de negocio y efectos |
| ----- | ----- | ----- | ----- |
| `Pending` / `WaitingParts` → `InProgress` | `Start` | `GestionTaller` + `Update` | Inicia una orden nueva o retoma una pausada por recambios. |
| `InProgress` → `WaitingParts` | `WaitForParts` | `GestionTaller` + `Update` | Pausa la reparación a la espera de piezas. |
| `InProgress` → `Completed` | `Complete` | `GestionTaller` + `Update` | Exige LaborHours > 0. Registra `CompletedAt = DateTime.UtcNow`. Cierra la orden (`IsClosed`) y avisa al cliente. |
| `Completed` → `Delivered` | `Deliver` | `SoloAdmin` | Marca el vehículo como entregado. Registra la fecha de entrega en `DeliveredAt`. |

## 4. Autorización y flujos principales

### 4.1. Permisos por rol

El acceso se controla en las consultas (`VisibleRepairs()`) y en cada operación con `RepairAuthorizationHandler` y `RepairPartAuthorizationHandler`.

| Rol | `Read` (Ver) | `Create` (Crear) | `Update` (Editar / Estados) | `AddWork` / Modificar piezas | `Delete` (Eliminar) |
| ----- | ----- | ----- | ----- | ----- | ----- |
| `Admin` | Todas las reparaciones | Sí (elige mecánico y tarifa) | Todas; si está cerrada, con confirmación | Todas; si está cerrada, con confirmación | Todas; devuelve stock solo si está abierta. Si está cerrada, con confirmación |
| `Mechanic` | Solo reparaciones asignadas | Sí (autoasignado y tarifa fija 45 €/h) | Solo asignadas y **no** cerradas (`Completed` / `Delivered`) | Solo asignadas y **no** cerradas | No permitido |
| `Customer` y `User` | Solo reparaciones de sus propios vehículos (`OwnerId`) | No permitido | No permitido | No permitido | No permitido |

> **Reparaciones cerradas:** con estado `Completed` o `Delivered` (`Repair.IsClosed`), el mecánico no puede modificar la orden ni sus piezas. Los handlers autorizan al `Admin`, y los controladores le exigen además `confirmClosed=true` al editar, eliminar, o añadir, cambiar y quitar piezas. Las vistas muestran una casilla de confirmación.

### 4.2. Decisión de `RepairAuthorizationHandler`

Resumen de lo que evalúa `HandleRequirementAsync` para conceder o denegar el acceso a una `Repair`:

```mermaid
flowchart TD
    A(["Petición AuthorizeAsync(User, Repair, Op)"]) --> B{"¿Existe Claim NameIdentifier?"}
    B -- No --> DENY["Denegar (Forbid)"]
    B -- Sí --> D{"¿Rol Admin?"}
    D -- Sí --> OK(["Conceder (Succeed)"])
    D -- No --> E{"¿Rol Mechanic?"}

    E -- Sí --> F{"¿MechanicId == userId?"}
    F -- No --> LOG1["LogWarning + Denegar"]
    F -- Sí --> G{"¿Op == Read?"}
    G -- Sí --> OK
    G -- No --> H{"¿Op en Update o AddWork y Estado abierto?"}
    H -- Sí --> OK
    H -- No --> LOG2["LogWarning + Denegar"]

    E -- No --> I{"¿Op == Read y Vehicle.OwnerId == userId?"}
    I -- Sí --> OK
    I -- No --> LOG3["LogWarning + Denegar"]
```

### 4.3. Añadir y quitar piezas

Flujo PRG (Post-Redirect-Get) cuando el personal añade o quita una pieza desde `Details.cshtml`, con el ajuste de stock:

```mermaid
sequenceDiagram
    actor Staff as Admin / Mecánico
    participant View as Details.cshtml
    participant Ctrl as RepairsController
    participant Auth as RepairAuthorizationHandler
    participant Dom as Repair (Dominio)
    participant DB as ApplicationDbContext

    Note over Staff,DB: Flujo 1: Añadir pieza (AddPart)
    Staff->>View: Selecciona recambio y cantidad y pulsa «Añadir pieza»
    View->>Ctrl: POST /Repairs/AddPart (id, sparePartId, quantity + CSRF)
    Ctrl->>DB: Cargar Repair (+ RepairParts)
    Ctrl->>Auth: AuthorizeAsync(User, repair, AddWork)
    Auth-->>Ctrl: Succeeded
    opt Reparación cerrada sin confirmClosed
        Ctrl-->>View: Redirect Details + TempData Error
    end
    Ctrl->>DB: Buscar SparePart por sparePartId
    Ctrl->>Dom: repair.AddPart(sparePart, quantity)
    alt Stock suficiente y cantidad válida
        Dom-->>Ctrl: Añade RepairPart y descuenta Stock
        Ctrl->>DB: SaveChangesAsync()
        Ctrl-->>View: Redirect Details + TempData Message
    else Error de dominio (sin stock / rango inválido)
        Dom-->>Ctrl: Excepción (InvalidOperation / ArgumentOutOfRange)
        Ctrl-->>View: Redirect Details + TempData Error
    end

    Note over Staff,DB: Flujo 2: Retirar pieza (RemovePart)
    Staff->>View: Pulsa Quitar y confirma diálogo JS
    View->>Ctrl: POST /Repairs/RemovePart (id, repairPartId + CSRF)
    Ctrl->>DB: Cargar RepairPart (+ Repair, SparePart)
    Ctrl->>Auth: AuthorizeAsync(User, repair, AddWork)
    Auth-->>Ctrl: Succeeded
    opt Reparación cerrada sin confirmClosed
        Ctrl-->>View: Redirect Details + TempData Error
    end
    Ctrl->>DB: SparePart.Stock += Quantity y Remove(repairPart)
    Ctrl->>DB: SaveChangesAsync()
    Ctrl-->>View: Redirect Details + TempData Message
```

## 5. Componentes

### 5.1. [`RepairsController`](../Controllers/RepairsController.cs)

Reúne el CRUD, los cambios de estado y la gestión de las piezas de una reparación.

1. **Dependencias:** `ApplicationDbContext` para los datos, `UserManager<ApplicationUser>` para consultar los mecánicos e `IAuthorizationService` para los permisos por recurso.
2. **Visibilidad (`VisibleRepairs`):** filtra la consulta `IQueryable<Repair>` por rol antes de cargar los datos.
3. **Detalle:** `Include()` y `ThenInclude()` traen vehículo, mecánico y piezas en una sola consulta. El controlador evalúa `Update`, `Delete` y `AddWork` para decidir qué botones muestra la vista, y solo consulta los recambios con `Stock > 0` (con `AsNoTracking()`) si la cuenta puede añadir piezas.
4. **Campos reservados (`Create` y `Edit`):** si un `Mechanic` manipula la petición para cambiar el mecánico o la tarifa (`HourlyRate`), el servidor restablece esos valores y limpia sus errores de `ModelState`.
5. **Stock:**
   - `AddPart` delega en el método de dominio `repair.AddPart(sparePart, quantity)` y muestra sus excepciones en `TempData["Error"]`.
   - `RemovePart`, y `DeleteConfirmed` si la reparación está abierta, devuelven las unidades al almacén (`Stock += Quantity`).
6. **Reparaciones cerradas:** `Edit`, `DeleteConfirmed`, `AddPart` y `RemovePart` rechazan el cambio si no llega `confirmClosed=true`.
7. **Fechas:** el formulario trabaja en hora local y la base guarda UTC; una fecha sin cambios conserva el instante exacto.
8. **Concurrencia:** `Stock` y `Status` son tokens de concurrencia; un conflicto no guarda nada y muestra un aviso.
9. **Falsificación de peticiones (CSRF):** las acciones `POST` llevan `[ValidateAntiForgeryToken]`, además del filtro global `AutoValidateAntiforgeryTokenAttribute`.

### 5.2. Handlers de autorización por recurso

Los dos heredan de `AuthorizationHandler<OperationAuthorizationRequirement, TResource>` y deciden según los datos de la entidad, lo que evita accesos a recursos ajenos (IDOR/BOLA):

- [`RepairAuthorizationHandler`](../Authorization/RepairAuthorizationHandler.cs): comprueba el claim `NameIdentifier`, concede todo al `Admin`, limita al `Mechanic` a sus reparaciones abiertas y permite `Read` al propietario del vehículo.
- [`RepairPartAuthorizationHandler`](../Authorization/RepairPartAuthorizationHandler.cs): aplica las mismas reglas a cada línea a través de `resource.Repair`. Si la reparación está cerrada, el `Mechanic` solo puede leer.

### 5.3. Detalle: [`Views/Repairs/Details.cshtml`](../Views/Repairs/Details.cshtml)

Es la pantalla de trabajo de una reparación: desglose del coste, aviso al cliente cuando el estado es `Completed`, botones de cambio de estado y gestión de piezas con PRG y token antifalsificación.

### 5.4. Formulario: [`Views/Repairs/Form.cshtml`](../Views/Repairs/Form.cshtml)

Sirve para `Create` y `Edit`. El estado y la fecha de cierre son de solo lectura; los cambios de estado pasan por las acciones del detalle. Los campos de mecánico y tarifa están deshabilitados para quien no es `Admin`, y el servidor lo vuelve a comprobar.

### 5.5. Listados: [`Repairs/Index.cshtml`](../Views/Repairs/Index.cshtml) y [`RepairParts/Index.cshtml`](../Views/RepairParts/Index.cshtml)

En el listado de reparaciones, **Editar** solo aparece para `Admin`, o para `Mechanic` si la reparación no está `Completed` ni `Delivered`. En piezas usadas, `canModify` muestra editar y borrar siempre al `Admin`, y al `Mechanic` solo si la reparación está abierta.

## 6. Buenas prácticas aplicadas

- **Defensa en profundidad:** ocultar botones en las vistas mejora la experiencia, pero el controlador y los handlers vuelven a validar cada operación.
- **Auditoría:** los handlers registran con `ILogger` los intentos de acceso a recursos ajenos.
- **Stock sin descuadres:** las operaciones de stock acompañan al alta, la retirada y el borrado de piezas y reparaciones.
- **Sin reenvíos accidentales:** el patrón PRG y los mensajes en `TempData["Message"]` y `TempData["Error"]` evitan repetir un formulario al recargar la página.
