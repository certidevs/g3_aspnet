# Modelo de datos

Diagrama entidad-relación (ER) del sistema. GitHub renderiza los bloques `mermaid` de forma nativa. El esquema se crea a partir de las entidades de [`Models/`](../Models) y de la configuración de [`ApplicationDbContext`](../Data/ApplicationDbContext.cs).

Documentos relacionados: [README](../README.md) · [Guía funcional](guia-funcional.md).

## Diagrama ER

```mermaid
erDiagram
    ApplicationUser ||--o{ Vehicle : "es propietario de"
    ApplicationUser ||--o{ Repair : "tiene asignadas"
    Vehicle ||--o{ Repair : "tiene"
    Repair ||--o{ RepairPart : "usa"
    SparePart ||--o{ RepairPart : "se usa en"

    ApplicationUser {
        string Id PK
        string UserName
        string Email
        string DisplayName
        string AvatarFileName
        datetime CreatedAt
        bool IsActive
    }

    Vehicle {
        int Id PK
        string LicensePlate
        string VIN
        string Brand
        string Model
        int Year
        enum FuelType
        int Mileage
        string ImageFileName
        string OwnerId FK
    }

    Repair {
        int Id PK
        int VehicleId FK
        string MechanicId FK
        enum RepairType
        enum Status
        string Description
        datetime OpenedAt
        datetime CompletedAt
        datetime DeliveredAt
        int MileageAtEntry
        decimal LaborHours
        decimal HourlyRate
    }

    SparePart {
        int Id PK
        string Reference
        string Name
        string Brand
        decimal UnitPrice
        int Stock
        int MinStock
    }

    RepairPart {
        int Id PK
        int RepairId FK
        int SparePartId FK
        int Quantity
        decimal UnitPrice
    }
```

Leyenda: `PK` clave primaria, `FK` clave ajena, `||` exactamente uno, `o{` cero o muchos.

## Relaciones

| Relación | Cardinalidad | Clave ajena | Al borrar el padre |
|---|---|---|---|
| `ApplicationUser` → `Vehicle` | 1 : 0..* | `Vehicle.OwnerId` | Restringido |
| `ApplicationUser` → `Repair` | 1 : 0..* | `Repair.MechanicId` | Restringido |
| `Vehicle` → `Repair` | 1 : 0..* | `Repair.VehicleId` | Restringido |
| `Repair` → `RepairPart` | 1 : 0..* | `RepairPart.RepairId` | En cascada |
| `SparePart` → `RepairPart` | 1 : 0..* | `RepairPart.SparePartId` | Restringido |

`Repair` y `SparePart` forman una relación N:M que se resuelve con `RepairPart`. Esta tabla guarda además la cantidad y el precio unitario de cada línea.

## Entidades

Los nombres de campo son los de las propiedades C#.

### ApplicationUser

Extiende `IdentityUser`. Los campos de Identity (contraseña, roles, bloqueo) no se listan.

| Campo | Tipo | Restricciones |
|---|---|---|
| `Id` | string | PK |
| `UserName` | string | Requerido; de Identity |
| `Email` | string | Único por configuración de Identity (`RequireUniqueEmail`) |
| `DisplayName` | string | Opcional; máx. 100 caracteres |
| `AvatarFileName` | string | Opcional; máx. 260 caracteres |
| `CreatedAt` | datetime | Requerido; UTC |
| `IsActive` | bool | Por defecto `true` |

### Vehicle

| Campo | Tipo | Restricciones |
|---|---|---|
| `Id` | int | PK |
| `LicensePlate` | string | Requerido; único; máx. 10 caracteres |
| `VIN` | string | Requerido; máx. 17 caracteres. El formulario exige exactamente 17 letras o números, sin I, O ni Q |
| `Brand` | string | Requerido; máx. 50 caracteres |
| `Model` | string | Requerido; máx. 50 caracteres |
| `Year` | int | Entre 1950 y 2100 |
| `FuelType` | enum | Ver [valores](#valores-de-los-enums) |
| `Mileage` | int | Entre 0 y 2 000 000 |
| `ImageFileName` | string | Opcional; máx. 260 caracteres (`wwwroot/uploads/vehicles`) |
| `OwnerId` | string | Requerido; FK → `ApplicationUser.Id`. Al guardar se exige una cuenta con rol `Customer` |

### Repair

| Campo | Tipo | Restricciones |
|---|---|---|
| `Id` | int | PK |
| `VehicleId` | int | FK → `Vehicle.Id` |
| `MechanicId` | string | FK → `ApplicationUser.Id` |
| `RepairType` | enum | Ver [valores](#valores-de-los-enums) |
| `Status` | enum | Ver [valores](#valores-de-los-enums) |
| `Description` | string | Requerido; máx. 500 caracteres |
| `OpenedAt` | datetime | Por defecto, fecha actual UTC |
| `CompletedAt` | datetime | Opcional |
| `DeliveredAt` | datetime | Opcional; se registra al entregar (UTC) |
| `MileageAtEntry` | int | Entre 0 y 2 000 000 |
| `LaborHours` | decimal | Entre 0 y 1000 |
| `HourlyRate` | decimal | Entre 0 y 1000 |

`TotalCost` e `IsClosed` (estado `Completed` o `Delivered`) son propiedades calculadas y no se almacenan.

### SparePart

| Campo | Tipo | Restricciones |
|---|---|---|
| `Id` | int | PK |
| `Reference` | string | Requerido; único; máx. 50 caracteres |
| `Name` | string | Requerido; máx. 100 caracteres |
| `Brand` | string | Máx. 50 caracteres |
| `UnitPrice` | decimal | Entre 0 y 100 000 |
| `Stock` | int | Entre 0 y 100 000 |
| `MinStock` | int | Entre 0 y 100 000 |

### RepairPart

| Campo | Tipo | Restricciones |
|---|---|---|
| `Id` | int | PK |
| `RepairId` | int | FK → `Repair.Id` |
| `SparePartId` | int | FK → `SparePart.Id` |
| `Quantity` | int | Entre 1 y 1000 |
| `UnitPrice` | decimal | Entre 0 y 100 000; precio en el momento del uso |

## Valores de los enums

Los enums se guardan como entero, en el orden indicado a partir de 0. No hay conversión a texto configurada.

### Repair.Status

| Valor | Etiqueta en la interfaz |
|---|---|
| `Pending` | Pendiente |
| `InProgress` | En progreso |
| `WaitingParts` | Esperando recambios |
| `Completed` | Lista para entregar («Lista para recoger» para el cliente) |
| `Delivered` | Entregada |

### Repair.RepairType

El campo se llama `RepairType` en el código.

| Valor | Etiqueta en la interfaz |
|---|---|
| `OilChange` | Cambio de aceite |
| `GeneralInspection` | Inspección general |
| `BrakeFluidChange` | Cambio de líquido de frenos |
| `Tires` | Neumáticos |
| `Bodywork` | Carrocería |
| `Painting` | Pintura |
| `Other` | Otro |

### Vehicle.FuelType

| Valor | Etiqueta en la interfaz |
|---|---|
| `Petrol` | Gasolina |
| `Diesel` | Diésel |
| `Hybrid` | Híbrido |
| `Electric` | Eléctrico |
| `LPG` | GLP |

## Flujo de datos

```mermaid
flowchart LR
    A["1. Alta del vehículo<br/>Vehicle.OwnerId = ApplicationUser.Id"]
    B["2. Apertura de la reparación<br/>VehicleId, MechanicId,<br/>RepairType, Status, OpenedAt"]
    C["3. Piezas utilizadas<br/>RepairPart: Quantity y UnitPrice<br/>Stock del recambio -= Quantity"]
    D["4. Cierre y entrega<br/>Complete: Status y CompletedAt<br/>Deliver: Status y DeliveredAt"]

    A --> B --> C --> D
```

1. Un vehículo pertenece a una cuenta mediante `Vehicle.OwnerId`.
2. Una reparación referencia el vehículo y la cuenta del mecánico asignado.
3. Cada pieza usada es una fila de `RepairPart`. La aplicación descuenta `SparePart.Stock` al guardarla.
4. El estado cambia con las acciones del detalle, no desde el formulario. Al completar se registra `CompletedAt` y, al entregar, `DeliveredAt`. Ver el [ciclo de vida](guia-funcional.md#ciclo-de-vida-de-una-reparación).

El descuento de stock lo hace la lógica de la aplicación en `Repair.AddPart` y en los controladores. La base de datos no lo gestiona.

### Cálculo del coste

```text
Coste = (LaborHours × HourlyRate) + Σ(Quantity × UnitPrice)
```
