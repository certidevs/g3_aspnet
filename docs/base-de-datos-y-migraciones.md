# Base de datos y migraciones

La aplicación usa Entity Framework Core con SQLite o PostgreSQL según `Database:Provider`. El contexto [`ApplicationDbContext`](../Data/ApplicationDbContext.cs) hereda de `IdentityDbContext<ApplicationUser>` y reúne las tablas de Identity y las entidades del taller.

Documentos relacionados: [Modelo de datos](diagrama-er.md) · [Arquitectura](arquitectura.md) · [Configuración](configuracion.md).

## Entidades y relaciones

- `ApplicationUser` representa las cuentas y se relaciona con sus vehículos y reparaciones asignadas a mecánicos.
- `Vehicle` tiene un propietario y puede tener varias reparaciones.
- `Repair` pertenece a un vehículo y referencia un mecánico.
- `RepairPart` enlaza una reparación con un recambio, guardando cantidad y precio unitario histórico.
- `SparePart` representa el catálogo y su stock.

`Repair` y `SparePart` forman una relación N:M mediante `RepairPart`. La configuración de borrado es `Restrict` para las relaciones históricas y `Cascade` entre `Repair` y sus líneas `RepairPart`. La matrícula (`Vehicle.LicensePlate`) y la referencia del recambio (`SparePart.Reference`) tienen índice único. El diagrama ER y las propiedades completas están en [Modelo de datos](diagrama-er.md).

## Concurrencia

`SparePart.Stock` y `Repair.Status` son tokens de concurrencia: EF Core solo actualiza la fila si conservan el valor leído. Si otra petición los cambió, `SaveChanges` falla sin guardar nada y [`DataConflictFilter`](../Filters/DataConflictFilter.cs) muestra un aviso. El filtro trata igual las colisiones de índices únicos y claves ajenas. No cambian el esquema.

## Ciclo de vida de la base

Al arrancar, [`DbInitializer`](../Data/DbInitializer.cs) sigue estos pasos:

```mermaid
flowchart TD
    A["Arranque"] --> B{"Database:RecreateOnStartup?"}
    B -->|Sí| C["EnsureDeleted: borra la base"]
    B -->|No| P{"Proveedor"}
    C --> P
    P -->|SQLite| D["EnsureCreated"]
    P -->|PostgreSQL| M["Adopta el esquema anterior si corresponde y aplica migraciones"]
    M --> E
    D --> E["Crea los roles que falten"]
    E --> F{"AdminAccount configurado<br/>y sin ningún Admin?"}
    F -->|Sí| G["Crea el administrador inicial"]
    F -->|No| H{"SeedData:Enabled<br/>y base sin cuentas al empezar?"}
    G --> H
    H -->|Sí| I["Carga cuentas y datos demo"]
    H -->|No| J["Lista"]
    I --> J
```

| Clave | `appsettings.json` | `Development` |
|---|:---:|:---:|
| `Database:RecreateOnStartup` | `false` | `true` |
| `SeedData:Enabled` | `false` | `true` |

- Los perfiles `http` y `https` usan `Development`: **cada arranque local borra la base**.
- Con `Database:RecreateOnStartup=false` se conservan los datos. El valor `true` ejecuta el borrado también con PostgreSQL. En Docker hace falta además montar un volumen.
- Con `SeedData:Profile=Development` (por defecto), los datos demo solo se cargan en una base sin cuentas.
- Con `SeedData:Profile=Production`, [`ProductionDemoSeed`](../Data/ProductionDemoSeed.cs) carga automáticamente el conjunto realista si aún no existen vehículos ni reparaciones (incluso si ya existe una cuenta `Admin` previa), usando `SeedData:Password` si se define o su clave demo por defecto. Desactivar el seed después no elimina los datos ya creados.

### Administrador inicial

Se define con `AdminAccount:UserName`, `AdminAccount:Email` y `AdminAccount:Password`.

- Solo se crea si no existe ningún administrador. Después estos valores se ignoran y no cambian la contraseña.
- Si ya hay una cuenta con ese usuario o email, no se asciende: se registra un error y la aplicación arranca.
- Si falta alguno de los tres valores, o la contraseña no cumple las reglas, la aplicación no arranca.
- Si no se define y no hay administrador, el arranque registra un aviso.

## Migraciones

El proveedor selecciona la estrategia de esquema en cualquier entorno. PostgreSQL aplica las migraciones pendientes. SQLite (desarrollo y pruebas) sigue creando el esquema con `EnsureCreated` y, en `Development`, lo recrea al arrancar.

| Entorno | Proveedor | Esquema |
|---|---|---|
| Desarrollo y pruebas | SQLite | `EnsureCreated` (sin migraciones) |
| Producción (Cloud Run) | PostgreSQL | `Migrate` al arrancar, con las migraciones de [`Migrations/`](../Migrations) |

Las migraciones de `Migrations/` están generadas para PostgreSQL. Al arrancar con `Database:Provider=PostgreSQL`, [`DbInitializer`](../Data/DbInitializer.cs) aplica las pendientes. EF Core bloquea la base mientras migra, así que varias instancias de Cloud Run a la vez no se pisan.

### Base de producción anterior a las migraciones

El inicializador reconoce el esquema PostgreSQL anterior cuando existe `AspNetUsers` y no hay migraciones registradas. En el primer arranque, la aplicación añade `Repairs.DeliveredAt` si falta y registra `InitialCreate` como aplicada. No hace falta ejecutar nada a mano. Haz antes una copia: `gcloud sql backups create --instance=g3-aspnet-pg --project="$(gcloud config get-value project)"`.

### Cambiar el modelo

1. Modifica las entidades y `ApplicationDbContext`.
2. Genera la migración con valores ficticios de diseño:

   ```bash
   dotnet tool restore
   Database__Provider=PostgreSQL ConnectionStrings__DefaultConnection="Host=localhost;Database=x;Username=x;Password=x" \
     dotnet ef migrations add NombreDelCambio
   ```

3. Revisa el archivo generado y súbelo con el cambio. Al desplegar, la aplicación lo aplica sola.

No edites una migración ya desplegada: crea otra nueva.

## Cambios en el modelo

Para modificar una relación:

1. Actualiza la entidad en `Models/`.
2. Configura la relación y su comportamiento `OnDelete` en `ApplicationDbContext`.
3. Ajusta los datos demo en `DbInitializer`, si corresponde.
4. Actualiza las pruebas y el [diagrama ER](diagrama-er.md).

El flujo de vehículo → reparación → piezas y el ajuste de stock están descritos en el [modelo de datos](diagrama-er.md#flujo-de-datos).
