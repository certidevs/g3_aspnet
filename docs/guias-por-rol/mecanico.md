# Guía de uso: mecánico

El mecánico registra vehículos y gestiona las reparaciones que tiene asignadas. Inicia sesión y usa el menú **Taller**.

## Esquema del trabajo

```mermaid
flowchart TD
    A([Iniciar sesión]) --> B[Registrar vehículo y asignar cliente]
    B --> C[Crear reparación asignada a mi cuenta]
    C --> D[Iniciar reparación]
    D --> E{¿Faltan recambios?}
    E -- Sí --> F[Marcar esperando recambios]
    F --> G[Retomar reparación]
    G --> H[Añadir piezas y registrar trabajo]
    E -- No --> H
    H --> I[Completar reparación]
    I --> J[Administrador entrega el vehículo]
```

Las piezas se pueden añadir mientras la reparación admita cambios. La aplicación comprueba el stock al registrarlas.

## Estados de la reparación

```mermaid
stateDiagram-v2
    [*] --> Pendiente
    Pendiente --> En_progreso: Iniciar
    En_progreso --> Esperando_recambios: Esperando recambios
    Esperando_recambios --> En_progreso: Retomar
    En_progreso --> Lista_para_entregar: Completar
    Lista_para_entregar --> Entregada: Entrega por administrador
```

## Registrar un vehículo y una reparación

1. En **Taller → Vehículos**, crea el vehículo y asígnalo a un cliente.
2. En **Taller → Reparaciones**, crea una reparación para el vehículo e introduce los datos solicitados. Queda asignada a tu cuenta y comienza en estado **Pendiente**.
3. Abre el detalle de la reparación para consultar sus datos y registrar el trabajo.

## Registrar piezas y avanzar el trabajo

1. Consulta las existencias en **Taller → Recambios**.
2. En el detalle de tu reparación, añade las piezas y cantidades utilizadas; también puedes hacerlo desde **Taller → Piezas usadas**. El stock disminuye al añadirlas y se repone al quitarlas. Si no hay suficiente stock, la aplicación lo indica.
3. Según avance el trabajo, utiliza las acciones disponibles: **Iniciar reparación**, **Esperando recambios**, **Retomar reparación** y **Completar reparación**.
4. Una reparación completada queda cerrada para el mecánico. La entrega al cliente corresponde al administrador.

Puedes consultar y gestionar los vehículos y el catálogo de recambios. En las reparaciones y piezas usadas, el acceso depende de la asignación y del estado de la reparación. Los vehículos con reparaciones y los recambios utilizados no se pueden eliminar.

En el menú de tu nombre puedes editar el perfil, configurar 2FA desde **Mi perfil** y cerrar sesión. Consulta [Demostración](../demo.md) para un recorrido de ejemplo.
