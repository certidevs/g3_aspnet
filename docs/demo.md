# Demostración

Cuentas y guion para recorrer la aplicación con los datos de ejemplo.

Documentos relacionados: [README](../README.md) · [Guía funcional](guia-funcional.md) · [Modelo de datos](diagrama-er.md).

> [!WARNING]
> Las cuentas de [Usuarios de ejemplo](#usuarios-de-ejemplo) son solo para desarrollo local.
> `appsettings.json` desactiva `SeedData:Enabled`; lo activan `Development` y el despliegue de demostración en Cloud Run, que carga sus propias [cuentas realistas](#cuentas-realistas-de-producción).
> No lo actives en ningún otro entorno compartido: desactivarlo después no elimina las cuentas ya creadas.

## Antes de empezar

1. Arranca la aplicación como se indica en el [README](../README.md#ejecutar-en-local).
2. Con el perfil `http` (`Development`), cada arranque borra y recrea la base de datos y vuelve a cargar los datos de ejemplo.
3. Abre <http://localhost:5107>.

## Usuarios de ejemplo

El inicializador crea cuentas de demostración asociadas a los roles `Admin`, `Mechanic`, `Customer` y `User`. Sus nombres de usuario están en [`Data/DbInitializer.cs`](../Data/DbInitializer.cs).

| Perfil | Usuarios |
|---|---|
| `Admin` | `admin` |
| `Mechanic` | `mechanic`, `mechanic2`, `mechanic3` |
| `Customer` | `customer`, `customer2`, `customer3` |
| `User` | `user` |

Esta documentación no publica contraseñas. Usa estas cuentas únicamente en un entorno local de demostración.

## Datos de ejemplo

- 7 vehículos repartidos entre los tres clientes.
- 9 recambios.
- 13 reparaciones con todos los estados y varios tipos.

| Cliente | Matrículas |
|---|---|
| `customer` | `1234ABC`, `5678DEF`, `9012GHI` |
| `customer2` | `3456JKL`, `7890MNP` |
| `customer3` | `2468RST`, `1357VWX` |

## Cuentas realistas de producción

Cuando se despliega con `SeedData:Enabled=true` y `SeedData:Profile=Production` ([`Data/ProductionDemoSeed.cs`](../Data/ProductionDemoSeed.cs)), se carga automáticamente un conjunto realista de demostración (con la contraseña por defecto de `ProductionDemoSeed.DefaultPassword`, sobrescribible mediante `SeedData:Password` en Secret Manager):

| Perfil | Usuarios | Descripción |
|---|---|---|
| `Admin` | `carlos.mendoza` | Jefe de taller y recepción (además de cualquier `Admin` real ya existente) |
| `Mechanic` | `javier.molina`, `elena.navarro`, `raul.ortega`, `sergio.blasco` | Mecánica general, híbridos/eléctricos, frenos/distribución y carrocería/pintura |
| `Customer` | `laura.sanchez`, `miguel.torres`, `carmen.delgado`, `alejandro.romero`, `patricia.vega`, `david.iglesias` | 13 vehículos con matrículas españolas DGT reales y 24 órdenes en los 5 estados |
| `User` | `andrea.castro` | Cuenta recién registrada sin vehículos (muestra contacto, WhatsApp, mapa y horario) |

## Recorrido de 3 minutos y 30 segundos

Antes del directo, arranca la aplicación una vez, comprueba la portada y prepara dos sesiones independientes de navegador: una para `mechanic` y otra para `customer`. La guía de [primeros pasos](primeros-pasos.md) explica qué base se recrea. Anota antes de presentar el stock del filtro de aceite (`BOS-0451103`) en **Taller → Recambios**.

> [!IMPORTANT]
> Durante la demo **no abras «Mi perfil → Seguridad 2FA»** en una cuenta que tengas iniciada también en otra ventana o navegador: al generar la clave TOTP por primera vez se renueva el sello de seguridad de Identity y **se cierra automáticamente la otra sesión**.

| Tiempo | Acción | Qué debe ver el público |
|---|---|---|
| 0:00–0:25 | Muestra la portada y pasa a la sesión del mecánico. | Entrada al taller, resumen de trabajo en curso y listado de reparaciones asignadas con acciones rápidas en línea. |
| 0:25–1:30 | Crea una reparación para `1234ABC` (Renault Clio con 87 500 km actuales). Elige **Cambio de aceite**, deja la fecha propuesta, indica **88 000 km** como kilometraje de entrada, escribe «Revisión de filtro demo» como descripción e indica **1 hora**. | Reparación pendiente, asignada a `mechanic`, con 45,00 € de mano de obra. |
| 1:30–2:30 | Desde el detalle añade **1 Filtro de aceite** (`BOS-0451103`). Consulta el catálogo y vuelve al detalle. | Con el precio de ejemplo, la pieza cuesta 14,50 €. El stock se descuenta en 1 unidad y el coste total muestra **59,50 € (sin IVA)**. |
| 2:30–3:30 | En la sesión de `customer`, abre Reparaciones y selecciona «Revisión de filtro demo». | El cliente encuentra el trabajo de su vehículo y consulta el estado, las piezas y el coste total (sin IVA). |

Si falta tiempo, termina en el detalle del mecánico. Para ampliar, intenta añadir más unidades que el stock disponible y comprueba que la cantidad se conserva. Si ensayas varias veces, identifica cada reparación con una descripción distinta.

## Escenarios para una sesión larga

### 1. Administración de cuentas

1. Inicia sesión con la cuenta de demostración `admin`.
2. Abre **Administración de usuarios** y busca una cuenta.
3. Edita la cuenta `user` y cambia su rol de **Usuario** a **Cliente**.
4. Intenta eliminar tu propia cuenta. La aplicación lo rechaza con un mensaje.

### 2. Vista del cliente

1. Cierra sesión e inicia con la cuenta de demostración `customer`.
2. Abre **Taller → Vehículos**. Solo aparecen `1234ABC`, `5678DEF` y `9012GHI`.
3. Abre **Taller → Reparaciones** y entra en el detalle de una. Se ven mecánico, estado, piezas y coste total **(sin IVA)**; si está cerrada, permite **Descargar factura** en PDF (donde se desglosa el IVA).
4. Comprueba que el cliente solo accede a sus vehículos y reparaciones (sin ver el stock ni la gestión interna de almacén).
5. Inicia con `customer2` y comprueba que ve otros vehículos.

### 3. Trabajo del mecánico

1. Inicia con la cuenta de demostración `mechanic`.
2. Crea un vehículo en **Taller → Vehículos** y asígnalo a un cliente.
3. Crea una reparación para ese vehículo. Elige el tipo e indica las horas. Queda **Pendiente**, asignada a `mechanic` y con la tarifa de 45 €/h.
4. Anota el stock de un recambio en **Taller → Recambios**.
5. En el detalle de la reparación, añade ese recambio. También se puede hacer desde **Taller → Piezas usadas**.
6. Vuelve a **Recambios**. El stock ha bajado en la cantidad añadida.
7. Prueba a añadir más unidades de las que hay. La aplicación avisa de que no hay stock suficiente.
8. Quita la línea. El stock se repone.
9. En el detalle, pulsa **Iniciar reparación**, **Esperando recambios**, **Retomar reparación** y **Completar reparación**. La reparación queda cerrada para el mecánico.
10. Inicia con `admin`, abre la reparación y pulsa **Entregar vehículo al cliente**. Al intentar editarla se pide confirmación.

### 4. Protección del historial

1. Intenta eliminar el vehículo `1234ABC` o cualquiera con reparaciones. La aplicación lo impide.
2. Intenta eliminar un recambio que figure en alguna reparación. La aplicación lo impide.

### 5. Precio histórico

1. Inicia con `admin` y abre la reparación de `1234ABC` con el cambio de aceite. La línea del aceite 5W30 figura a 36,90 €.
2. Abre el recambio «Aceite 5W30 5L». El catálogo figura a 38,90 €.
3. Cambia el precio del recambio.
4. Vuelve a la reparación. El precio de la línea no cambia.

### 6. Registro y tema

1. Cierra sesión y usa **Crear cuenta**. El formulario no pide rol: la cuenta recibe `User`.
2. Edita el perfil y sube un avatar.
3. Cambia entre tema claro y oscuro con el botón de la barra.

### 7. Doble factor (opcional)

> [!CAUTION]
> Haz esta prueba con una cuenta que no tengas abierta en otra ventana de la demo: abrir por primera vez **Seguridad 2FA** rota el sello de seguridad y cierra el resto de sesiones de ese usuario.

1. Abre **Mi perfil → Seguridad 2FA** y escanea el código QR con una app autenticadora.
2. Introduce el código de 6 dígitos y activa la 2FA.
3. Cierra sesión y vuelve a entrar. Se pide el código.
4. Con el perfil local predeterminado, el reinicio recrea la base y elimina también la configuración de 2FA. En una base persistente se conserva.
