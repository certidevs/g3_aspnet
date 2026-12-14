# Observabilidad

Cómo saber qué hace la aplicación, en local y en producción, sin tener que reproducir los fallos a ciegas.
Usamos **OpenTelemetry**, el estándar abierto para las tres señales:

| Señal | Qué responde | Ejemplo en el taller |
|---|---|---|
| **Logs** | ¿Qué ha pasado? | «Contraseña incorrecta para usuario 4d01…» |
| **Trazas** | ¿Por dónde ha pasado la petición y cuánto ha tardado cada tramo? | `GET Repairs/Invoice` tarda 0,46 s, 0,40 s de ellos en generar el PDF |
| **Métricas** | ¿Cuántas veces y con qué tendencia? | Intentos fallidos de inicio de sesión en la última hora |

Además están las sondas de salud de siempre: `/health/live` (el proceso responde) y `/health/ready` (también llega a la base de datos).

## 1. Qué está implementado

| Pieza | Dónde | Qué hace |
|---|---|---|
| Configuración de OpenTelemetry | `Services/Observability/ObservabilityExtensions.cs` | Trazas de ASP.NET Core y Npgsql, métricas de .NET, EF Core y del taller, y exportación por el protocolo de OpenTelemetry (OTLP) si hay destino |
| Métricas del taller | `Services/Observability/TallerTelemetry.cs` | Contadores e histograma propios (tabla siguiente) |
| Eventos de negocio | `Services/Observability/TallerMetricsInterceptor.cs` | Interceptor de EF Core: detecta altas, cambios de estado y stock bajo al guardar, sea cual sea la pantalla |
| Logs para Google Cloud | `Services/Observability/GoogleCloudConsoleFormatter.cs` | Una línea JSON por log con nivel, enlace a la traza y formato de Error Reporting |
| Panel local | `observability/compose.yaml` | Panel de .NET Aspire en Docker |

No se trazan `/health`, `/lib`, `/css`, `/js`, `/images` ni el favicon: solo añadirían ruido y coste.
Cada petición aparece con su controlador y acción (`GET Repairs/Details`), nunca con identificadores, para que el número de nombres distintos siga siendo pequeño.

### Métricas propias (medidor `G3AspNet.Taller`)

| Métrica | Tipo | Etiquetas | Cuándo se emite |
|---|---|---|---|
| `taller.repairs.created` | Contador | `taller.repair.type` | Al guardar una reparación nueva |
| `taller.repairs.status_changes` | Contador | `taller.repair.status.from`, `taller.repair.status.to` | Al guardar un cambio de estado (iniciar, esperar piezas, completar, entregar o editar) |
| `taller.invoices.generated` | Contador | — | Al descargar una factura |
| `taller.invoices.duration` | Histograma (s) | — | Tiempo de generación del PDF |
| `taller.logins` | Contador | `taller.login.result` (`success`, `failed`, `locked_out`, `two_factor_required`), `taller.login.method` (`password`, `2fa`) | En cada intento de login |
| `taller.spare_parts.low_stock` | Contador | — | Cuando un recambio pasa de estar por encima de su stock mínimo a estar en él o por debajo |

Los eventos de reparaciones y de stock también se escriben como logs con identificador fijo (`RepairCreated`, `RepairStatusChanged`, `SparePartLowStock`). En producción sirven para crear métricas basadas en logs (apartado 4).

Las métricas solo se emiten si el guardado termina bien: un error al guardar no cuenta.
Las altas de los datos demo también cuentan, porque pasan por el mismo `SaveChanges`.

### Métricas que ya trae .NET

`http.server.request.duration` (latencia y códigos de respuesta por ruta), `http.server.active_requests`, autenticación y autorización de ASP.NET Core, limitador de peticiones, `System.Runtime` (memoria, GC, hilos), EF Core y conexiones de Npgsql (solo con PostgreSQL).

## 2. Verlo en local

1. Arranca el panel de Aspire (necesita Docker):

   ```bash
   docker compose -f observability/compose.yaml up -d
   ```

2. Arranca la app con el perfil **`http-observabilidad`**. En Rider se elige en el desplegable de configuraciones; desde la terminal:

   ```bash
   dotnet run --launch-profile http-observabilidad
   ```

   El perfil solo añade `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317`. Con el perfil `http` normal no se exporta nada y la app funciona igual.

3. Usa la aplicación y abre <http://localhost:18888>:
   - **Traces**: cada petición con sus tramos. La factura muestra el tramo «Generar factura PDF».
   - **Metrics** → recurso `g3-aspnet` → `G3AspNet.Taller`.
   - **Structured logs**: cada log enlaza con su traza.

   Las métricas se envían cada 60 segundos. Para verlas antes, exporta `OTEL_METRIC_EXPORT_INTERVAL=5000`.

4. Para detenerlo, ejecuta `docker compose -f observability/compose.yaml down`. El panel guarda todo en memoria, así que al detenerlo se borra.

| Trazas | Métricas | Logs |
|---|---|---|
| ![Traza de una factura](img/observabilidad-traza-factura.png) | ![Métricas del taller](img/observabilidad-metricas.png) | ![Logs estructurados](img/observabilidad-logs.png) |

El panel no tiene contraseña y sus puertos solo escuchan en `127.0.0.1`: es para tu equipo, no lo expongas a la red.

## 3. Producción en Cloud Run

Sin infraestructura nueva ni coste fijo:

| Qué | Cómo |
|---|---|
| **Logs con nivel y en una línea** | `appsettings.Production.json` activa `Observability:LogFormat=GoogleCloud`. Antes cada línea de una traza de pila llegaba como un log distinto y sin nivel. |
| **Logs enlazados con la petición** | Cloud Run envía la cabecera `traceparent`; el log incluye `logging.googleapis.com/trace`, y en el Explorador de registros los logs aparecen dentro de la petición que los generó. `cloudbuild.yaml` pasa el proyecto en `Observability__GoogleCloudProjectId`. |
| **Errores agrupados** | Los logs de nivel Error con excepción llevan el tipo de Error Reporting: aparecen en **Error Reporting** agrupados, con recuento y primera y última vez. |
| **Datos filtrables** | Los valores de cada mensaje van en `jsonPayload.data`, por ejemplo `jsonPayload.data.RepairId=42`. |
| **Métricas de peticiones** | Cloud Run ya publica en Cloud Monitoring, sin configurar nada, el recuento de peticiones por código, la latencia, las instancias, la CPU y la memoria. |
| **Trazas de petición** | Cloud Run envía a Cloud Trace una muestra de las peticiones. |

### Buscar un error que te reporta un usuario

La página de error muestra un **ID de solicitud** con la forma `00-<trace>-<span>-01`. Copia el tramo `<trace>` (32 caracteres) y búscalo en el Explorador de registros:

```text
trace="projects/PROYECTO/traces/<trace>"
```

Aparecen todos los logs de esa petición, incluida la excepción.

### Consultas útiles en el Explorador de registros

```text
-- Errores de la app
resource.type="cloud_run_revision" AND resource.labels.service_name="g3-aspnet" AND severity>=ERROR

-- Cambios de estado de reparaciones
jsonPayload.eventName="RepairStatusChanged"

-- Inicios de sesión fallidos
jsonPayload.category="G3AspNet.Controllers.AccountController" AND severity=WARNING
```

## 4. Métricas de negocio en producción (métricas basadas en logs)

Mientras no haya colector (apartado 6), las métricas del taller se obtienen en producción a partir de los logs. Se crean una vez por proyecto:

```bash
gcloud logging metrics create taller_repair_status_changes \
  --description="Cambios de estado de reparaciones" \
  --log-filter='resource.type="cloud_run_revision" AND resource.labels.service_name="g3-aspnet" AND jsonPayload.eventName="RepairStatusChanged"'

gcloud logging metrics create taller_low_stock \
  --description="Recambios que bajan de su stock mínimo" \
  --log-filter='resource.type="cloud_run_revision" AND resource.labels.service_name="g3-aspnet" AND jsonPayload.eventName="SparePartLowStock"'

gcloud logging metrics create taller_failed_logins \
  --description="Intentos fallidos de inicio de sesión" \
  --log-filter='resource.type="cloud_run_revision" AND resource.labels.service_name="g3-aspnet" AND jsonPayload.category="G3AspNet.Controllers.AccountController" AND severity=WARNING'
```

Aparecen en Cloud Monitoring como `logging.googleapis.com/user/<nombre>`. Para separar por estado, añade en la consola una etiqueta extraída de `jsonPayload.data.ToStatus`.

## 5. Alertas y objetivos de servicio propuestos

| Objetivo | Indicador | Umbral de alerta | Dónde |
|---|---|---|---|
| Disponibilidad 99,5 % mensual | Comprobación de disponibilidad sobre `/health/ready` cada 5 min desde 3 regiones | 2 fallos seguidos | Monitoring → Uptime checks |
| Errores de servidor < 1 % | `run.googleapis.com/request_count` con `response_code_class="5xx"` entre el total | > 2 % durante 5 min | Monitoring → Alerting |
| Latencia p95 < 1,5 s | `run.googleapis.com/request_latencies`, percentil 95 | > 2 s durante 10 min | Monitoring → Alerting |
| Errores nuevos | Error Reporting | Cada error nuevo | Error Reporting → notificaciones |
| Posible ataque de contraseñas | `taller_failed_logins` | > 30 en 5 min | Monitoring → Alerting |
| Reposición de stock | `taller_low_stock` | > 0 en 1 h, aviso al responsable de almacén | Monitoring → Alerting |

El canal de aviso (correo del equipo) se configura en Monitoring → Alerting → Notification channels.
Con `--min-instances=0`, la primera petición tras un rato sin uso tarda más por el arranque en frío: tenlo en cuenta al fijar el umbral de latencia o excluye esas peticiones.

## 6. Siguiente fase: trazas y métricas OTLP en Google Cloud

> No está desplegado. Requiere cambiar el despliegue y no se ha probado en la nube.

Para llevar a Cloud Trace y Cloud Monitoring las trazas con todos sus tramos (consultas a PostgreSQL, PDF) y las métricas del taller tal cual, se añade el colector de OpenTelemetry de Google como **contenedor auxiliar (sidecar)** del servicio de Cloud Run:

1. Da al servicio de ejecución los roles `roles/cloudtrace.agent` y `roles/monitoring.metricWriter`.
2. Guarda la configuración del colector en Secret Manager (por ejemplo `otel-collector-config`):

   ```yaml
   receivers:
     otlp:
       protocols:
         grpc:
           endpoint: localhost:4317
   processors:
     memory_limiter: { check_interval: 1s, limit_percentage: 65, spike_limit_percentage: 20 }
     resourcedetection: { detectors: [env, gcp], timeout: 2s }
     batch: { send_batch_size: 200, timeout: 5s }
   exporters:
     googlecloud: {}
     googlemanagedprometheus: {}
   extensions:
     health_check: { endpoint: 0.0.0.0:13133 }
   service:
     extensions: [health_check]
     pipelines:
       traces:  { receivers: [otlp], processors: [memory_limiter, resourcedetection, batch], exporters: [googlecloud] }
       metrics: { receivers: [otlp], processors: [memory_limiter, resourcedetection, batch], exporters: [googlemanagedprometheus] }
   ```

3. Añade al servicio el contenedor del colector de Google (`otelcol-google`) con esa configuración montada desde el secreto, y a la app las variables:

   ```text
   OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317
   OTEL_EXPORTER_OTLP_PROTOCOL=grpc
   Observability__OtlpLogs=false   # los logs ya llegan por la salida estándar
   ```

4. Con varios contenedores, el paso `deploy` de `cloudbuild.yaml` tiene que indicar qué contenedor actualiza la imagen.

Guía oficial: «Write OTLP traces and metrics using an OpenTelemetry sidecar» en la documentación de Cloud Run.

## 7. Coste y privacidad

- **Coste:** con el tráfico de este proyecto, todo queda dentro de los niveles gratuitos de Cloud Logging, Cloud Trace, Error Reporting y las métricas de Cloud Run. Las métricas basadas en logs y las de la fase 6 se facturan como métricas personalizadas si se supera la cuota gratuita: revisa la página de precios de Google Cloud Observability antes de activarlas.
- **Privacidad:** los logs guardan identificadores internos de usuario y, en los inicios de sesión fallidos, el nombre o correo que se escribió. No se registran contraseñas ni datos de vehículos. El bucket `_Default` de Cloud Logging conserva los logs 30 días, el mismo plazo que indica la [política de privacidad](../Views/Legal/Privacidad.cshtml) para los registros técnicos.

## 8. Pruebas

- `tests/G3AspNet.Tests/GoogleCloudConsoleFormatterTests.cs`: formato JSON, niveles, enlace con la traza, datos y Error Reporting.
- `tests/G3AspNet.Tests/Integration/TallerTelemetryTests.cs`: las métricas se emiten al recorrer los flujos reales (crear e iniciar una reparación, inicio de sesión fallido, factura y stock bajo).
