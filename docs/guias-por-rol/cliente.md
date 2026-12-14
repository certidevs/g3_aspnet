# Guía de uso: cliente

El cliente consulta el seguimiento de sus vehículos y reparaciones. Inicia sesión con tu cuenta de cliente.

1. En **Inicio** verás una tarjeta por vehículo con el estado de cada reparación y un aviso cuando haya una lista para recoger.
2. Abre **Taller → Vehículos** para ver tus vehículos y entra en uno para consultar su detalle.
3. Abre **Taller → Reparaciones** y selecciona una reparación para consultar su estado, mecánico, piezas y coste total (sin IVA). Si está cerrada, puedes **Descargar factura** en PDF.
4. En **Taller → Piezas usadas**, consulta las piezas montadas en tus reparaciones.

El catálogo de recambios y el stock del almacén son de uso interno del taller.

Los vehículos y reparaciones visibles dependen de su relación con tu cuenta. Si falta un vehículo o necesitas modificar sus datos, contacta con el taller.

Desde el menú de tu nombre puedes abrir **Mi perfil**, editar tus datos, configurar **Seguridad 2FA** y cerrar sesión. Para probar el recorrido con cuentas locales, consulta [Demostración](../demo.md).

## Esquema de consulta

```mermaid
flowchart TD
    A([Iniciar sesión]) --> B{¿Qué quieres consultar?}
    B --> C[Taller → Vehículos]
    C --> D[Abrir uno de tus vehículos]
    B --> E[Taller → Reparaciones]
    E --> F[Abrir una reparación propia]
    F --> G[Consultar estado, piezas y coste]
    G --> K[Descargar factura si está cerrada]
    B --> H[Taller → Piezas usadas]
    B --> J[Mi perfil]
```

Si falta un vehículo, pide al taller que compruebe su propietario y tu cuenta.
