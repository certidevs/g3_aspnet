# Guía de pruebas manuales en el sitio web (roles, seguridad y taller)

Esta guía permite verificar manualmente en el navegador todas las funcionalidades del ERP de taller mecánico y las reglas de seguridad OWASP implementadas en la rama `feat/roles-owasp-security`.

---

## 1. Arranque de la aplicación

Desde la raíz del repositorio:

```bash
dotnet run
```

URLs de acceso (según [`Properties/launchSettings.json`](../Properties/launchSettings.json)):

- **HTTP:** `http://localhost:5107`
- **HTTPS:** `https://localhost:7022`

> **Nota sobre la base de datos en desarrollo:** En cada arranque, [`DbInitializer`](../Data/DbInitializer.cs) recrea la base SQLite (`App_Data/g3.db`) con datos de ejemplo limpios.

---

## 2. Cuentas de prueba disponibles

| Usuario | Contraseña | Rol | Alcance en el taller |
| :--- | :--- | :--- | :--- |
| `admin` | `Admin123!` | `Admin` | Control total de usuarios, vehículos, recambios, reparaciones y tarifas |
| `mechanic` | `Mechanic123!` | `Mechanic` | Vehículos y recambios; reparaciones/piezas asignadas a `mechanic` (salvo `Delivered`) |
| `mechanic2` | `Mechanic123!` | `Mechanic` | Reparaciones asignadas a `mechanic2` (útil para probar aislamiento entre mecánicos) |
| `mechanic3` | `Mechanic123!` | `Mechanic` | Reparaciones asignadas a `mechanic3` |
| `customer` | `Customer123!` | `Customer` | Solo lectura de sus propios vehículos (`1234ABC`, `5678DEF`, `9012GHI`) y sus reparaciones |
| `customer2` | `Customer123!` | `Customer` | Solo lectura de sus vehículos (`3456JKL`, `7890MNP`) |
| `customer3` | `Customer123!` | `Customer` | Solo lectura de sus vehículos (`2468RST`, `1357VWX`) |
| `user` | `User123!` | `User` | Usuario sin vehículos asignados; puede consultar recambios y su perfil |

---

## 3. Batería de pruebas por escenario

### A. Usuario anónimo (sin sesión)

1. Abre una ventana de incógnito en `http://localhost:5107`.
   - **Esperado:** Carga la página de inicio (`200 OK`), muestra **Iniciar sesión** y **Crear cuenta**, y **no aparece** el desplegable **Taller** en la barra superior.
2. Intenta navegar directamente por URL a cualquiera de estas rutas:
   - `/Vehicle`
   - `/Repairs`
   - `/RepairParts`
   - `/SpareParts`
   - `/Users`
   - `/Profile`
   - **Esperado:** Redirección automática a `/account/login?ReturnUrl=...`.
3. En `/account/register`, inspecciona el selector de rol (si se muestra) o intenta enviar `Rol=Admin` desde DevTools:
   - **Esperado:** El registro público solo acepta `User` y rechaza cualquier escalado de privilegios.

---

### B. Protección contra fuerza bruta (Lockout y Rate Limiting)

1. **Bloqueo de cuenta (`Lockout`):** En `/account/login`, intenta iniciar sesión 5 veces seguidas con `user` y una contraseña incorrecta.
   - **Esperado:** En el 5.º fallo aparece el mensaje de cuenta bloqueada temporalmente (`15` minutos).
2. **Rate limiting por IP (`429`):** Realiza más de `10` peticiones `POST` en menos de `1` minuto contra `/account/login` (por ejemplo, recargando y reenviando el formulario rápidamente).
   - **Esperado:** El servidor responde con código HTTP `429 Too Many Requests`.

---

### C. Rol `Customer` y `User` (mínimo privilegio y anti-IDOR)

1. Inicia sesión como `customer` (`Customer123!`):
   - Ve a **Taller → Vehículos** (`/Vehicle`).
     - **Esperado:** Solo aparecen sus 3 vehículos (`1234ABC`, `5678DEF`, `9012GHI`). No se muestran botones **Nuevo vehículo**, **Editar** ni **Eliminar**.
   - Entra en **Ver** de `1234ABC` y abre el enlace de una de sus reparaciones.
     - **Esperado:** Permite consultar el detalle, pero no muestra botones de edición/eliminación ni el formulario inline para añadir piezas.
   - Ve a **Taller → Recambios** (`/SpareParts`).
     - **Esperado:** Puede ver el catálogo y el detalle de un recambio, pero sin botones de **Nuevo recambio**, **Editar** o **Eliminar**, y en el historial de uso del recambio solo ve sus propias matrículas.
   - **Prueba negativa IDOR (acceso a recursos ajenos):**
     - Anota el ID de un vehículo de `customer2` (por ejemplo, mirando primero como `admin` cuál es el ID de `3456JKL`, normalmente `/Vehicle/Details/4`) o de una reparación suya.
     - Como `customer`, escribe manualmente `/Vehicle/Details/4`, `/Repairs/Details/7`, `/Vehicle/Create`, `/Repairs/Create`, `/RepairParts/Create`, `/SpareParts/Create` y `/Users`.
     - **Esperado:** En todos los casos muestra la página de **Acceso denegado** (`/account/accessdenied`).
2. Inicia sesión como `user` (`User123!`):
   - Ve a `/Vehicle`, `/Repairs` y `/RepairParts`.
   - **Esperado:** Listados vacíos (sin datos de otros clientes) y acceso denegado ante cualquier ID ajeno o ruta de creación/edición.

---

### D. Rol `Mechanic` (asignación, estado `Delivered` y anti-overposting)

Inicia sesión como `mechanic` (`Mechanic123!`):

1. **Acceso permitido a reparaciones propias activas:**
   - Ve a **Taller → Reparaciones** (`/Repairs`).
     - **Esperado:** Solo se listan las reparaciones asignadas a `mechanic`.
   - Abre una reparación abierta (por ejemplo, la de estado `Pending` del Toyota Yaris `9012GHI`):
     - **Esperado:** Muestra **Editar** y el bloque **Añadir pieza** en el detalle, pero **no** muestra **Eliminar** (reservado a `Admin`).
   - Prueba **Editar** la reparación:
     - **Esperado:** Los campos **Mecánico** y **Tarifa por hora (€)** aparecen deshabilitados (solo lectura).
   - Prueba el formulario inline **Añadir pieza** y luego **Quitar**:
     - **Esperado:** Descuenta stock en `/SpareParts` al añadir y lo restablece al quitar.
2. **Bloqueo en reparaciones entregadas (`Delivered`):**
   - Entra en el detalle de la reparación `#1` (Renault Clio `1234ABC`, estado `Delivered`) y prueba a navegar manualmente a `/Repairs/Edit/1`:
     - **Esperado:** En el detalle no aparecen botones de edición ni añadir piezas; al forzar `/Repairs/Edit/1` redirige a `/account/accessdenied`.
3. **Aislamiento entre mecánicos (anti-IDOR):**
   - Prueba a entrar por URL en una reparación de `mechanic2` (por ejemplo, `/Repairs/Details/2` o `/Repairs/Edit/2`) o en una línea de pieza de esa reparación (`/RepairParts/Edit/...`):
     - **Esperado:** Redirige a `/account/accessdenied`.
   - En `/RepairParts/Create`, comprueba el desplegable de reparaciones:
     - **Esperado:** Solo aparecen reparaciones asignadas a `mechanic` que no estén en estado `Delivered`.
4. **Restricciones de borrado y administración:**
   - Fuerza `/Repairs/Delete/5` (o cualquier ID existente) y `/Users`:
     - **Esperado:** Acceso denegado.
5. **Prueba de anti-overposting (DevTools / Inspector):**
   - En `/Repairs/Edit/{idAsignado}`, abre el inspector del navegador, habilita temporalmente el `<select>` de `MechanicId` o añade/edita un `<input name="HourlyRate" value="999">` y guarda.
   - **Esperado:** El servidor ignora el cambio de mecánico y mantiene intacta la tarifa original.
   - Igual en `/RepairParts/Edit/{idPropio}`: el mecánico no ve ni puede alterar `UnitPrice`.

---

### E. Rol `Admin` (gestión total, usuarios y revocación de sesión)

Inicia sesión como `admin` (`Admin123!`):

1. **Taller:**
   - En `/Vehicle`, `/Repairs`, `/RepairParts` y `/SpareParts` ve **todos** los registros.
   - Puede reasignar el **Mecánico** y cambiar la **Tarifa por hora (€)** en `/Repairs/Edit/{id}`, eliminar reparaciones (devolviendo stock automáticamente) y modificar el precio unitario en `/RepairParts/Edit/{id}`.
   - Comprueba el filtro de stock bajo navegando a `/SpareParts?lowStock=true`.
     - **Esperado:** Filtra únicamente recambios con `Stock <= MinStock`.
2. **Administración de usuarios (`/Users`):**
   - Entra en **Administración de usuarios** (`/Users`).
   - En **Crear usuario** y **Editar**, verifica que el desplegable de **Rol** ofrece los 4 roles: `User`, `Customer`, `Mechanic`, `Admin`.
   - Intenta editar al único `admin` para cambiarle el rol o desactivar `Cuenta activa`:
     - **Esperado:** El sistema lo bloquea con error de validación (no puedes degradarte/desactivarte ni dejar el sistema sin administradores activos).
3. **Revocación de sesiones (`SecurityStamp` + `IsActive`):**
   - En una **ventana de incógnito**, inicia sesión como `customer`.
   - En tu **ventana normal como `admin`**, edita a `customer`, desmarca **Cuenta activa** (o cámbiale el rol) y guarda.
   - Espera ~2 minutos (`SecurityStampValidatorOptions.ValidationInterval`) y recarga cualquier página en la ventana de incógnito de `customer`:
     - **Esperado:** La sesión anterior queda invalidada y redirige a `/account/login`.

---

### F. Autenticación en dos pasos (2FA TOTP)

1. Inicia sesión como `admin` y ve a **Mi perfil** (`/Profile`):
   - **Esperado:** Aparece el aviso amarillo recomendando activar 2FA TOTP para cuentas `Admin`, con el botón **Seguridad 2FA**.
2. Entra en **Seguridad 2FA** (`/Profile/TwoFactor`):
   - Copia la clave secreta (`SharedKey`) o URI `otpauth://` en Google Authenticator / Bitwarden / Authy (o cualquier generador TOTP).
   - Introduce el código de 6 dígitos y pulsa **Activar 2FA**.
   - **Esperado:** Muestra el estado como activado.
3. Cierra sesión y vuelve a entrar en `/account/login` con `admin` / `Admin123!`:
   - **Esperado:** Redirige a `/Account/LoginWith2fa` solicitando el código de 6 dígitos antes de conceder la cookie de sesión.
4. *(Opcional)* Desde `/Profile/TwoFactor` vuelve a pulsar **Desactivar 2FA** si quieres dejar la cuenta de demo sin 2FA tras la prueba.

---

## 4. Comprobación rápida de pruebas automatizadas

Para validar de forma automática las pruebas unitarias y de integración de seguridad (con base SQLite temporal aislada):

```bash
dotnet build G3AspNet.csproj
dotnet test tests/G3AspNet.Tests/G3AspNet.Tests.csproj --filter "FullyQualifiedName!~RepairRelationshipTests"
```

- **Resultado esperado:** compilación con `0` advertencias / `0` errores y `29/29` pruebas superadas.
