# Guía de uso: usuario

El rol **User** es el que recibe una cuenta creada mediante **Crear cuenta**. Inicia sesión con tus credenciales para acceder a tu perfil y al menú **Taller**.

- En **Inicio** verás cómo contactar con el taller (teléfono, WhatsApp y mapa), los pasos para empezar y el horario.
- En **Taller → Reparaciones** y **Piezas usadas**, consulta los registros a los que tu cuenta tenga acceso. Si no tienes registros vinculados, las listas estarán vacías.
- Desde el menú de tu nombre, abre **Mi perfil** o **Editar perfil** para gestionar tus datos y avatar. En el perfil puedes configurar **Seguridad 2FA** con una aplicación autenticadora.
- Usa **Cerrar sesión** al terminar.

Las opciones **Vehículos** y **Recambios** no aparecen en el menú de este rol. Si necesitas acceder como cliente o trabajar en el taller, solicita al administrador que revise el rol de tu cuenta.

Para conocer las cuentas de prueba, consulta [Demostración](../demo.md).

## Esquema de acceso

```mermaid
flowchart TD
    A([Crear cuenta o iniciar sesión]) --> B[Cuenta con rol User]
    B --> C[Consultar contacto y horario del taller]
    B --> D[Consultar reparaciones y piezas accesibles]
    B --> E[Gestionar perfil y seguridad]
    B --> F{¿Necesitas otro acceso?}
    F -- Sí --> G[Solicitar revisión del rol al administrador]
```

Crear una cuenta asigna el rol User. Solo un administrador puede cambiarlo.
