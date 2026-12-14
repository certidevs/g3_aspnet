# Guía de uso: administrador

El administrador gestiona las cuentas y supervisa el trabajo del taller. Para entrar, inicia sesión y abre las opciones de la barra superior.

## Esquema de tareas

```mermaid
flowchart TD
    A([Iniciar sesión]) --> B{¿Qué necesitas gestionar?}
    B --> C[Administración de usuarios]
    C --> D[Buscar cuenta y editar datos o rol]
    B --> E[Taller]
    E --> F[Vehículos y propietarios]
    E --> G[Reparaciones y mecánicos]
    E --> H[Recambios y existencias]
    G --> I[Añadir piezas y seguir el estado]
    I --> J[Entregar vehículo cuando esté listo]
```

Los usuarios se gestionan desde **Administración de usuarios**; las operaciones del taller están en el menú **Taller**.

## Gestionar usuarios

1. Abre **Administración de usuarios**.
2. Busca una cuenta y abre su ficha para consultar o modificar sus datos y rol.
3. Guarda los cambios. La aplicación impide eliminar la propia cuenta.

## Gestionar el taller

- En **Taller → Vehículos**, consulta, crea o modifica vehículos y sus propietarios.
- En **Taller → Reparaciones**, crea una reparación, selecciona el vehículo y el mecánico y completa sus datos. Abre su detalle para consultar el trabajo y cambiar su estado.
- Desde el detalle de una reparación, añade piezas; también puedes trabajar desde **Taller → Piezas usadas**. La aplicación comprueba las existencias y ajusta el stock al añadir o quitar piezas.
- En **Taller → Recambios**, mantén el catálogo, sus precios y existencias. Los precios de las piezas ya registradas en reparaciones se conservan como histórico.
- Cuando una reparación esté completada, abre su detalle y selecciona **Entregar vehículo al cliente**. Para editar una reparación entregada se solicita confirmación.

No se puede eliminar un vehículo con reparaciones ni un recambio utilizado en ellas. El administrador puede eliminar reparaciones cuando corresponda.

## Cuenta personal

Desde el menú de tu nombre accede a **Mi perfil**, **Editar perfil** o **Cerrar sesión**. En el perfil puedes configurar **Seguridad 2FA** con una aplicación autenticadora.

Para practicar con datos de ejemplo, consulta [Demostración](../demo.md).
