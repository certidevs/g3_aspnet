# Dependencias

Registro de las dependencias del proyecto, su versión, su propósito y su estado de revisión.

**Última revisión:** 14 de diciembre de 2026 (contraste con los `.csproj` y `wwwroot/lib`)
**Entorno de ejecución:** .NET 10.0 (`net10.0`)
**SDK:** 10.0.100 (`global.json`, `rollForward: latestFeature`, sin preliminares)

## Esquema de base de datos

SQLite crea el esquema inicial y PostgreSQL usa migraciones de EF Core. Consulta el [procedimiento para cambiar el modelo](base-de-datos-y-migraciones.md#cambiar-el-modelo).

---

## 1. Dependencias de la aplicación (`G3AspNet.csproj`)

| Paquete NuGet | Versión | Tipo | Propósito | Estado | Notas |
|---|---|---|---|---|---|
| `Microsoft.EntityFrameworkCore.Sqlite` | 10.0.11 | Ejecución | ORM EF Core con base de datos SQLite | Activa | Debe coincidir con la versión de `Design` e `Identity.EntityFrameworkCore` |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.11 | Desarrollo | Herramientas de diseño de EF Core | Activa | `PrivateAssets=all`, herramientas para generar migraciones PostgreSQL |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.11 | Ejecución | Inicio de sesión, cookies, contraseñas y roles | Activa | Persistencia de Identity con EF Core |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | Ejecución | Proveedor de PostgreSQL | Activa | Migraciones del taller |
| `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` | 10.0.11 | Ejecución | Claves de protección de datos | Activa | Persistencia compartida en la base |
| `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | 10.0.11 | Ejecución | Sonda de disponibilidad | Activa | Comprueba el contexto EF Core |
| `QRCoder` | 1.9.0 | Ejecución | Código QR en SVG para configurar el 2FA | Activa | Licencia MIT. Se genera en el servidor. Arrastra `System.Drawing.Common` 6.0.0 |
| `QuestPDF` | 2026.9.2 | Ejecución | Facturas en PDF | Activa | [Licencia Community](https://www.questpdf.com/license/) con condiciones (entre ellas, ingresos anuales bajo 1 M USD en empresas). No es una licencia OSI |
| `OpenTelemetry.Extensions.Hosting` | 1.21.0 | Ejecución | Registro de trazas, métricas y logs | Activa | Licencia Apache 2.0. Consulta [Observabilidad](observabilidad.md) |
| `OpenTelemetry.Instrumentation.AspNetCore` | 1.21.0 | Ejecución | Trazas y métricas de las peticiones HTTP | Activa | Licencia Apache 2.0 |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.21.0 | Ejecución | Exportación OTLP | Activa | Solo exporta si se define `OTEL_EXPORTER_OTLP_ENDPOINT` |
| `SkiaSharp` + `SkiaSharp.NativeAssets.Linux.NoDependencies` | 4.159.0 | Ejecución | Miniaturas WebP de avatares y fotos de vehículos | Activa | Licencia MIT. El paquete `NoDependencies` incluye `libSkiaSharp.so` sin depender de `fontconfig`, así que la imagen Docker no necesita paquetes extra. Se descartó ImageSharp 4 porque exige clave de licencia en las compilaciones Release |

## 2. Dependencias de pruebas (`tests/G3AspNet.Tests/G3AspNet.Tests.csproj`)

| Paquete NuGet | Versión | Tipo | Propósito | Estado | Notas |
|---|---|---|---|---|---|
| `Microsoft.AspNetCore.Mvc.Testing` | 10.0.0 | Pruebas | Arranque en memoria para las pruebas de integración | Activa | |
| `Microsoft.NET.Test.Sdk` | 17.14.1 | Pruebas | Infraestructura para `dotnet test` | Activa | |
| `xunit` | 2.9.3 | Pruebas | Framework de pruebas unitarias | Activa | |
| `xunit.runner.visualstudio` | 3.1.4 | Pruebas | Adaptador para Rider y Visual Studio | Activa | |

**Referencia de proyecto:** `G3AspNet.Tests` → `G3AspNet.csproj`

## 3. Librerías de la interfaz web (`wwwroot/lib`)

| Librería | Versión | Propósito | Notas |
|---|---|---|---|
| AdminLTE | 4.10.4 | Estilos y componentes del panel | MIT. Solo `adminlte.min.css`, que **ya incluye Bootstrap**; no se carga `adminlte.js` porque no hay barra lateral |
| Bootstrap | 5.3.8 | JavaScript de componentes | Versión que exige AdminLTE; su CSS no se enlaza |
| Chart.js | 4.6.2 | Gráfico de reparaciones por estado | MIT. Solo se carga en el inicio |
| jQuery | 3.7.1 | Dependencia de la validación en el cliente | |
| jQuery Validation | 1.21.0 | Validación en el cliente | |
| jQuery Validation Unobtrusive | 4.0.0 | Enlace con las anotaciones de los view models | |
| Font Awesome Free | 6.7.2 | Iconos | Solo `css/all.min.css` y `webfonts/`; antes se cargaba por CDN |

La plantilla `_Layout.cshtml` carga además las tipografías Oswald y Roboto desde Google Fonts (CDN).

La factura en PDF incrusta copias estáticas de esas dos familias, guardadas con su licencia (SIL Open Font License 1.1) en [`Services/Invoices/Fonts`](../Services/Invoices/Fonts).

## 4. Herramientas locales (`.config/dotnet-tools.json`)

| Herramienta | Versión | Notas |
|---|---|---|
| `dotnet-ef` | 10.0.11 | Herramienta local para generar migraciones PostgreSQL |

---

## 5. Historial de cambios

| Fecha | Paquete | De | A | Motivo | Responsable |
|---|---|---|---|---|---|
| 2026-10-19 | Todos | - | - | Alta inicial del registro | |
| 2026-11-26 | `QRCoder` | - | 1.9.0 | QR para configurar el 2FA | |
| 2026-11-27 | `QuestPDF` | - | 2026.9.2 | Facturas en PDF | |
| 2026-11-30 | AdminLTE | - | 4.10.4 | Componentes de los paneles de inicio | |
| 2026-11-30 | Chart.js | - | 4.6.2 | Gráfico del inicio de administración | |
| 2026-11-30 | Bootstrap | 5.3.3 | 5.3.8 | Requisito de AdminLTE | |
| 2026-12-01 | `Npgsql.EntityFrameworkCore.PostgreSQL` | - | 10.0.4 | Proveedor de PostgreSQL para Cloud SQL | |
| 2026-12-01 | `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` | - | 10.0.11 | Claves de Data Protection en la base y sonda de disponibilidad | |
| 2026-12-09 | `SkiaSharp`, `SkiaSharp.NativeAssets.Linux.NoDependencies` | - | 4.159.0 | Miniaturas automáticas de las imágenes subidas | |
| 2026-12-11 | `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Exporter.OpenTelemetryProtocol` | - | 1.21.0 | Observabilidad: trazas, métricas y logs | |

---

## 6. Procedimiento de revisión

Ejecuta estos comandos desde la raíz del proyecto:

```bash
# Paquetes con versiones nuevas disponibles
dotnet list package --outdated

# Paquetes con vulnerabilidades conocidas
dotnet list package --vulnerable --include-transitive

# Paquetes deprecados
dotnet list package --deprecated

# Restaurar y compilar tras cualquier cambio
dotnet restore
dotnet build
dotnet test
```

### Lista de comprobación al actualizar una dependencia

- [ ] Revisa las notas de la versión y los cambios que rompen la compatibilidad.
- [ ] Mantén alineadas las versiones de `Microsoft.EntityFrameworkCore.*` y `Microsoft.AspNetCore.Identity.*` (misma versión mayor y menor).
- [ ] Actualiza la versión en el `.csproj` correspondiente.
- [ ] Comprueba que `dotnet build` y `dotnet test` terminan sin errores.
- [ ] Si cambia el esquema, revisa la migración PostgreSQL y el arranque con SQLite.
- [ ] Anota el cambio en el [historial de cambios](#5-historial-de-cambios).

### Frecuencia recomendada

- **Cada mes:** ejecuta `dotnet list package --vulnerable` y `--outdated`.
- **Con cada parche de seguridad de .NET:** actualiza de inmediato.
- **Con cada versión mayor de .NET:** revisa el `global.json` y todos los `TargetFramework`.
