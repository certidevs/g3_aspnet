# Módulo de reparaciones

## 1. Introducción y Visión General

Este documento recoge y explica la implementación del **módulo de gestión de reparaciones y recambios** de la aplicación **G3AspNet**, desarrollada con **ASP.NET Core MVC** y **Entity Framework Core**.

El módulo está diseñado siguiendo principios sólidos de arquitectura y seguridad web:

* **Patrón MVC + ViewModels (DTOs):** Se evita exponer directamente las entidades de base de datos en los formularios de entrada (`RepairFormViewModel`), mitigando ataques de *overposting* (OWASP API3:2023).

* **Autorización en dos niveles:** Combina políticas basadas en roles (`GestionTaller`, `SoloAdmin`) con **autorización basada en recursos** (`IAuthorizationService` y `AuthorizationHandler`) para validar permisos según el usuario, la propiedad del recurso y el estado de la reparación.

* **Máquina de estados controlada:** El ciclo de vida de una orden de reparación no se edita libremente desde un desplegable, sino mediante acciones `POST` específicas con validaciones de negocio.

* **Integridad del inventario:** Añadir o retirar piezas y eliminar reparaciones abiertas actualiza automáticamente el stock de los recambios (`SpareParts`). Eliminar una reparación cerrada no lo modifica.

## 2. Arquitectura y Modelo de Datos

### 2.1. Arquitectura de Capas del Módulo

El siguiente diagrama muestra cómo interactúan las vistas Razor, el controlador, la capa de autorización y el contexto de Entity Framework Core ante una petición HTTP:

```mermaid
flowchart TB
    subgraph UI["Capa de Presentación (Vistas Razor)"]
        V1["Repairs/Index.cshtml"]
        V2["Repairs/Details.cshtml"]
        V3["Repairs/Form.cshtml"]
        V4["RepairParts/Index.cshtml"]
    end

    subgraph CTRL["Capa de Control"]
        RC["RepairsController<br/>[Authorize]"]
        VM["RepairFormViewModel<br/>(DTO Anti-Overposting)"]
    end

    subgraph AUTH["Capa de Autorización"]
        POL["Políticas de Rol<br/>(GestionTaller / SoloAdmin)"]
        SVC["IAuthorizationService"]
        RH["RepairAuthorizationHandler"]
        RPH["RepairPartAuthorizationHandler"]
    end

    subgraph DATA["Dominio y Persistencia (EF Core)"]
        CTX["ApplicationDbContext"]
        UM["UserManager&lt;ApplicationUser&gt;"]
        DB[("Base de Datos")]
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

### 2.2. Diagrama Entidad–Relación (Modelo del Dominio)

Las relaciones y los campos persistidos se describen en el [modelo de datos](diagrama-er.md). El coste total se calcula a partir de las horas, la tarifa y las líneas de piezas.

## 3. Ciclo de Vida de una Reparación (Máquina de Estados)

El estado de una reparación (`RepairStatus`) sigue un flujo estricto gestionado desde los botones de la vista de detalle y validado en `RepairsController`:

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

## 4. Autorización, Seguridad y Flujos Clave

### 4.1. Matriz de Permisos por Rol

El acceso a los datos está controlado tanto en consultas (`VisibleRepairs()`) como en operaciones puntuales mediante `RepairAuthorizationHandler` y `RepairPartAuthorizationHandler`.

| Rol | `Read` (Ver) | `Create` (Crear) | `Update` (Editar / Estados) | `AddWork` / Modificar piezas | `Delete` (Eliminar) |
| ----- | ----- | ----- | ----- | ----- | ----- |
| **Admin** | Todas las reparaciones | Sí (elige mecánico y tarifa) | Todas; si está cerrada, con confirmación | Todas; si está cerrada, con confirmación | Todas; devuelve stock solo si está abierta. Si está cerrada, con confirmación |
| **Mechanic** | Solo reparaciones asignadas | Sí (autoasignado y tarifa fija 45 €/h) | Solo asignadas y **no** cerradas (`Completed` / `Delivered`) | Solo asignadas y **no** cerradas | No permitido |
| **Customer / User** | Solo reparaciones de sus propios vehículos (`OwnerId`) | No permitido | No permitido | No permitido | No permitido |

> **Reparaciones cerradas:** con estado `Completed` o `Delivered` (`Repair.IsClosed`), el mecánico no puede modificar la orden ni sus piezas. Los handlers autorizan al `Admin`, y los controladores le exigen además `confirmClosed=true` al editar, eliminar, o añadir, cambiar y quitar piezas. Las vistas muestran una casilla de confirmación.

### 4.2. Diagrama de Decisión de `RepairAuthorizationHandler`

Este flujo resume la evaluación exacta que ejecuta `HandleRequirementAsync` para conceder o denegar el acceso sobre una entidad `Repair`:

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

### 4.3. Diagrama de Secuencia: Gestión de Piezas e Inventario

El siguiente diagrama detalla el flujo **PRG (Post–Redirect–Get)** cuando un técnico añade o retira una pieza desde `Details.cshtml`, garantizando la sincronización con el stock:

```mermaid
sequenceDiagram
    actor Staff as Admin / Mecánico
    participant View as Details.cshtml
    participant Ctrl as RepairsController
    participant Auth as RepairAuthorizationHandler
    participant Dom as Repair (Dominio)
    participant DB as ApplicationDbContext

    Note over Staff,DB: Flujo 1: Añadir pieza (AddPart)
    Staff->>View: Selecciona recambio y cantidad y pulsa "Añadir pieza"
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

## 5. Análisis Detallado por Componente

### 5.1. Controlador de Reparaciones (`RepairsController.cs`)

#### Explicación técnica

`RepairsController` centraliza el CRUD completo, las transiciones de estado y la gestión rápida de recambios asociados a una reparación:

1. **Inyección de dependencias:** Recibe `ApplicationDbContext` (acceso a datos), `UserManager<ApplicationUser>` (consulta de mecánicos por rol) e `IAuthorizationService` (evaluación de permisos por recurso).

2. **Filtrado de visibilidad (`VisibleRepairs`):** Aplica el principio de mínimo privilegio directamente sobre la consulta `IQueryable<Repair>` antes de materializar los datos en memoria.

3. **Carga previa en `Details`:** Utiliza `.Include()` y `.ThenInclude()` para traer vehículo, mecánico y piezas en una sola consulta. Además, evalúa `Update`, `Delete` y `AddWork` para pasar banderas booleanas a la vista (`ViewBag`) y solo consulta los recambios con `Stock > 0` (con `.AsNoTracking()`) si el usuario tiene permiso `canAddWork`.

4. **Protección contra *Overposting* (`Create` y `Edit`):** Si un usuario con rol `Mechanic` intenta manipular la petición HTTP para reasignar la orden a otro mecánico o alterar la tarifa por hora (`HourlyRate`), el controlador sobrescribe estos valores en el servidor y limpia los errores de `ModelState` correspondientes.

5. **Consistencia de inventario:**

   * En `AddPart`, delega la lógica de negocio al método de dominio `repair.AddPart(sparePart, quantity)`, capturando excepciones de dominio para mostrarlas en `TempData["Error"]`.

   * En `RemovePart`, y en `DeleteConfirmed` si la reparación no está cerrada, devuelve al stock del almacén (`Stock += Quantity`) las unidades reservadas en la reparación.

6. **Reparaciones cerradas:** `Edit`, `DeleteConfirmed`, `AddPart` y `RemovePart` rechazan los cambios sobre una orden cerrada si no llega `confirmClosed=true`.

7. **Fechas:** el formulario trabaja en hora local y la base guarda UTC; una fecha sin cambios conserva el instante exacto.

8. **Concurrencia:** `Stock` y `Status` son tokens de concurrencia; un conflicto no guarda nada y muestra un aviso.

9. **Seguridad CSRF:** Todas las acciones que modifican estado (`POST`) están protegidas con `[ValidateAntiForgeryToken]`.

Implementación: [RepairsController.cs](../Controllers/RepairsController.cs).

### 5.2. Handlers de Autorización Basada en Recursos

#### Explicación técnica

Ambos manejadores heredan de `AuthorizationHandler<OperationAuthorizationRequirement, TResource>` y permiten tomar decisiones de autorización que dependen de los datos concretos de la entidad consultada (mitigando vulnerabilidades **IDOR / BOLA**):

* **`RepairAuthorizationHandler`:** comprueba el claim `NameIdentifier`, concede control total al `Admin`, restringe al `Mechanic` a órdenes asignadas y abiertas, y permite `Read` al cliente propietario del vehículo.
* **`RepairPartAuthorizationHandler`:** aplica reglas equivalentes sobre cada línea de recambio navegando hacia `resource.Repair`. El `Mechanic` solo puede leer cuando la reparación padre está cerrada.

Implementación: [RepairAuthorizationHandler.cs](../Authorization/RepairAuthorizationHandler.cs).

Implementación: [RepairPartAuthorizationHandler.cs](../Authorization/RepairPartAuthorizationHandler.cs).

### 5.3. Vista de Detalle de Reparación (`Views/Repairs/Details.cshtml`)

#### Explicación técnica

Es la pantalla principal de trabajo de una reparación: desglose económico, aviso al cliente cuando el estado es `Completed`, botones de transición de estado y gestión de piezas con patrón PRG y token antifalsificación.

Implementación: [Details.cshtml](../Views/Repairs/Details.cshtml).

### 5.4. Formulario Reutilizable de Alta y Edición (`Views/Repairs/Form.cshtml`)

#### Explicación técnica

Sirve tanto para `Create` como para `Edit`. El estado y la fecha de cierre son de solo lectura; los cambios de estado pasan por las acciones de `Details`. Los campos de mecánico y tarifa quedan deshabilitados para no administradores, con validación real en el servidor.

Implementación: [Form.cshtml](../Views/Repairs/Form.cshtml).

### 5.5. Vistas de Listado (`Repairs/Index.cshtml` y `RepairParts/Index.cshtml`)

#### Explicación técnica

En el listado de reparaciones, Editar solo aparece para `Admin` o para `Mechanic` si la orden no está `Completed` ni `Delivered`. En piezas, `canModify` muestra edición y borrado al `Admin` siempre, y al `Mechanic` solo si la reparación asociada está abierta.

Implementación: [Index.cshtml](../Views/Repairs/Index.cshtml).

Implementación: [Index.cshtml](../Views/RepairParts/Index.cshtml).

## 6. Resumen de Buenas Prácticas Identificadas

* **Defensa en profundidad:** La ocultación de botones en las vistas Razor mejora la experiencia de usuario, pero toda la seguridad crítica se valida de nuevo en el controlador y en los `AuthorizationHandler`.

* **Auditoría de seguridad:** El uso de `ILogger` en los handlers facilita la detección de intentos de acceso indebido a recursos ajenos.

* **Integridad de datos:** Las operaciones de stock están sincronizadas con el alta, retirada y eliminación de reparaciones, evitando descuadres en el almacén.

* **Experiencia de usuario consistente:** El patrón **PRG (Post-Redirect-Get)** junto con mensajes en `TempData["Message"]` y `TempData["Error"]` previene reenvíos accidentales de formularios al recargar el navegador.
