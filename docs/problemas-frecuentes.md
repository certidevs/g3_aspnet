# Problemas frecuentes

Errores habituales al ejecutar o usar la aplicación: su causa, su solución y cómo comprobar que se ha resuelto.

Documentos relacionados: [Primeros pasos](primeros-pasos.md) · [Configuración](configuracion.md) · [Autenticación y roles](autenticacion-y-roles.md).

## Ejecución

### El puerto 5107 está ocupado

Otra aplicación usa el puerto. Para saber cuál, ejecuta `ss -ltnp | grep 5107` en Linux o `netstat -ano | findstr 5107` en Windows.
Cierra ese proceso o cambia `applicationUrl` en [`Properties/launchSettings.json`](../Properties/launchSettings.json).
Al arrancar de nuevo, la consola muestra `Now listening on:` con la dirección elegida.
En Docker el puerto es el `8080`.

### `dotnet` no encuentra el SDK

[`global.json`](../global.json) exige el SDK `10.0.100` o una versión posterior de la misma línea.
No admite versiones preliminares.
Comprueba tus versiones con `dotnet --list-sdks` e instala el SDK 10 si falta. La [guía de IDE](IDE-SETUP.md) explica cómo.
Dentro de la carpeta del repositorio, `dotnet --version` debe mostrar una versión `10.0`.

### Con el perfil `https` el navegador avisa del certificado

Falta confiar en el certificado de desarrollo:

```bash
dotnet dev-certs https --trust
```

Recarga la página: el aviso desaparece. El perfil `http` no lo necesita.

### En Docker no puedo mantener la sesión

La imagen se ejecuta en `Production`, donde la cookie de sesión exige HTTPS. Usa un proxy con TLS; consulta [Despliegue](despliegue.md#limitaciones).

### No hay ningún administrador

Fuera de `Development` las cuentas demo solo se cargan si `SeedData:Enabled` está activado, como en el despliegue de Cloud Run. Si no, define `AdminAccount__UserName`, `AdminAccount__Email` y `AdminAccount__Password` y reinicia; consulta [Administrador inicial](base-de-datos-y-migraciones.md#administrador-inicial). Después, inicia sesión con esa cuenta para comprobarlo.

### La aplicación no arranca y menciona el administrador inicial

Falta alguna de las tres variables `AdminAccount__*` o la contraseña no cumple las reglas. El mensaje indica cuál es el problema.

### Los datos desaparecen al reiniciar

En `Development` es el comportamiento previsto: `Database:RecreateOnStartup` está activado. En Docker, los datos se pierden al recrear el contenedor si no montas un volumen en `/app/App_Data`.

### Errores de base de datos tras actualizar la aplicación

Comprueba el proveedor efectivo y conserva una copia antes de intervenir. SQLite crea el esquema inicial, pero no actualiza tablas existentes. Con PostgreSQL, revisa los mensajes del inicializador y las migraciones pendientes. Para cambios de modelo y bases PostgreSQL anteriores al historial de migraciones, sigue la [guía de persistencia](base-de-datos-y-migraciones.md#migraciones).

## Cuentas y acceso

### No puedo iniciar sesión

- Comprueba el usuario (o el correo electrónico) y la contraseña. Las cuentas de ejemplo están en [Demostración](demo.md).
- Tras 5 intentos fallidos, la cuenta se bloquea 15 minutos. En `Development`, reiniciar la aplicación también la desbloquea, porque la base se recrea.
- Una cuenta desactivada por un administrador pierde la sesión.

### Aparece «Demasiadas peticiones» (429)

El inicio de sesión, la verificación en dos pasos y el registro admiten 10 envíos por minuto e IP. Espera un minuto y vuelve a intentarlo.

### He perdido el acceso a la app autenticadora

No hay códigos de recuperación. En `Development`, reiniciar la aplicación recrea la base y elimina la 2FA. En otros entornos no hay forma de recuperarla desde la interfaz.

### Al registrarme no puedo elegir rol

Es intencionado. El registro público siempre asigna `User`.
Un administrador puede cambiarlo desde **Administración de usuarios**.

### La contraseña no se acepta

Debe tener al menos 8 caracteres, un dígito y un carácter no alfanumérico.

### El avatar se rechaza

El archivo debe pesar como máximo 5 MiB y tener una de estas extensiones: `.jpg`, `.jpeg`, `.png`, `.gif` o `.webp`.
La aplicación también comprueba el contenido real del archivo.
Los límites están en `FileUploads:Images`, en [`appsettings.json`](../appsettings.json).

## Uso de la aplicación

### Un mecánico no ve una reparación

Cada mecánico ve solo las reparaciones que tiene asignadas. Un administrador puede reasignarla.

### No puedo modificar una reparación

Las reparaciones completadas o entregadas están cerradas. Solo un `Admin` puede modificarlas, marcando la casilla de confirmación.

### No puedo completar una reparación

Debe estar **En progreso** y tener horas de mano de obra apuntadas.

### Un cliente no ve ningún vehículo

Un `Customer` solo ve los vehículos cuyo propietario es su cuenta.
Revisa el propietario del vehículo.

### No aparece ningún mecánico o propietario en el desplegable

El de mecánico lista solo las cuentas con rol `Mechanic`.
El de propietario lista solo las cuentas con rol `Customer`.
Asigna el rol desde **Administración de usuarios**.

### No se puede eliminar un vehículo, un recambio o una cuenta

- Un vehículo con reparaciones no se elimina.
- Un recambio usado en alguna reparación no se elimina.
- Una cuenta con vehículos o reparaciones asignadas no se elimina; desactívala desde **Editar**.
- Tampoco puedes eliminar tu propia cuenta ni al último administrador.

Es la protección del historial. Consulta la [guía funcional](guia-funcional.md#protección-del-historial).

### «Otra persona ha modificado los datos mientras guardabas»

Dos peticiones han cambiado a la vez el mismo stock o la misma reparación. No se ha guardado la segunda: revisa los datos y repite la operación.

### Las fechas salen con una o dos horas de menos en Docker

El contenedor usa UTC. Arráncalo con `-e TZ=Europe/Madrid` y comprueba que la fecha de apertura de una reparación nueva coincide con tu hora.

### «No hay stock suficiente»

La cantidad pedida supera el stock del recambio.
Reduce la cantidad o aumenta el stock del recambio desde **Taller → Recambios**.

### Un recambio duplicado o una matrícula repetida

La referencia del recambio y la matrícula del vehículo son únicas.
Usa otra, o edita el registro existente.
