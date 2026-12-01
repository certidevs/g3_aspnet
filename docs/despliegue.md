# Despliegue

El repositorio incluye un `Dockerfile` multi-stage: restaura y publica con la imagen SDK de .NET 10 y ejecuta el resultado con el runtime de ASP.NET Core 10.

Documentos relacionados: [Configuración](configuracion.md) · [Base de datos y migraciones](base-de-datos-y-migraciones.md) · [Problemas frecuentes](problemas-frecuentes.md).

## Ejecutar con Docker

Desde la raíz del repositorio:

```bash
docker build --pull -t g3-aspnet .
```

`--pull` descarga los últimos parches de las imágenes base.

### Demo en local

```bash
docker run --rm -p 127.0.0.1:8080:8080 -e SeedData__Enabled=true g3-aspnet
```

Abre <http://localhost:8080>. Las cuentas están en [Demostración](demo.md). No publiques el puerto fuera de tu equipo con el seed activado.

### Detrás de un proxy con HTTPS

En el primer arranque, define el administrador. `read -rs` evita que la contraseña quede en el historial de la terminal:

```bash
export AdminAccount__UserName=gestor
export AdminAccount__Email=gestor@example.com
read -rs AdminAccount__Password && export AdminAccount__Password

docker run -d --name g3-aspnet --restart unless-stopped \
  -p 127.0.0.1:8080:8080 \
  -e AdminAccount__UserName -e AdminAccount__Email -e AdminAccount__Password \
  -e ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  -e TZ=Europe/Madrid \
  --read-only --tmpfs /tmp \
  --cap-drop=ALL --security-opt=no-new-privileges \
  -v g3-data:/app/App_Data \
  -v g3-avatars:/app/wwwroot/uploads/avatars \
  -v g3-keys:/home/app/.aspnet/DataProtection-Keys \
  g3-aspnet
```

Las variables de un contenedor se pueden leer con `docker inspect`. Cuando hayas iniciado sesión, activa la 2FA, elimina el contenedor y créalo de nuevo sin las tres variables `AdminAccount__*`. Los volúmenes conservan los datos.

`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` hace que la aplicación acepte las cabeceras `X-Forwarded-For` y `X-Forwarded-Proto` **de cualquier origen**. Actívalo solo si el contenedor es accesible únicamente a través del proxy.

## Qué incluye la imagen

| Aspecto | Valor |
|---|---|
| Imágenes base | .NET 10 sobre Ubuntu 24.04 (`10.0-noble`) |
| Puerto HTTP | `8080` (`ASPNETCORE_HTTP_PORTS`) |
| Zona horaria | UTC salvo que se defina `TZ`; las fechas se muestran en esa zona |
| Entorno | `Production` (`ASPNETCORE_ENVIRONMENT`) |
| Base de datos | Se conserva (`Database__RecreateOnStartup=false`) |
| Datos de ejemplo | Desactivados (`SeedData__Enabled=false`) |
| Usuario | Sin privilegios (`$APP_UID`) |
| Binarios | Propiedad de `root`, de solo lectura para la aplicación |
| Carpetas con escritura | `/app/App_Data`, `/app/wwwroot/uploads/avatars` y las claves de Data Protection |
| Comprobación de salud | Consulta `/health/live` cada 30 segundos (y `/health/ready` verifica la conexión a la base de datos) |
| Claves de Data Protection | Persistidas en la tabla `DataProtectionKeys` de la base de datos |
| Excluido | `tests/`, `docs/`, `scripts/`, `cloudbuild.yaml`, archivos de npm y de herramientas, y bases de datos locales |

## Despliegue en Google Cloud Platform (Cloud Run + Cloud SQL + Cloud Storage)

El repositorio incluye el aprovisionamiento inicial ([`scripts/gcp-setup.sh`](../scripts/gcp-setup.sh)) y el pipeline de construcción y despliegue ([`cloudbuild.yaml`](../cloudbuild.yaml)) para ejecutar el contenedor en **Google Cloud Run (Gen2)** en la región `europe-southwest1` (Madrid) con persistencia real:

| Componente | Servicio GCP | Propósito |
|---|---|---|
| Registro de imágenes | Artifact Registry (`g3-aspnet`) | Almacena imágenes inmutables por `BUILD_ID` con política de limpieza (últimas 5 versiones) |
| Ejecución | Cloud Run Gen2 (`g3-aspnet`) | HTTPS automático, escalado a 0 (`min-instances=0`, `max-instances=3`), usuario no-root |
| Base de datos | Cloud SQL PostgreSQL 16 (`g3-aspnet-pg`) | Persistencia transaccional y claves de Data Protection, conectado por Unix socket cifrado (Auth Proxy) |
| Avatares | Cloud Storage (`<PROJECT_ID>-g3-avatars`) | Montado como volumen GCS FUSE en `/app/wwwroot/uploads/avatars`, sin acceso público directo |
| Secretos | Secret Manager (`g3-aspnet-db-connection`) | Inyecta `ConnectionStrings__DefaultConnection` en runtime sin exponer contraseñas en git ni en logs |
| Identidad | Service Account `g3-aspnet-run` | Mínimo privilegio (`cloudsql.client`, `storage.objectUser` en el bucket y `secretmanager.secretAccessor` en el secreto) |

### 1. Aprovisionamiento inicial (una sola vez)

Asegúrate de tener `gcloud` autenticado y apuntando al proyecto deseado (`portfolio-ivanrilopa`):

```bash
chmod +x scripts/gcp-setup.sh
./scripts/gcp-setup.sh
```

El script es idempotente: habilita las APIs necesarias, crea Artifact Registry, el bucket de avatares, la instancia de Cloud SQL PostgreSQL 16 (`db-f1-micro`), la base de datos `g3_aspnet`, el usuario `g3_app`, guarda la cadena de conexión en Secret Manager y asigna los permisos mínimos a la Service Account y a Cloud Build.

### Actualizar una base existente: columna `DeliveredAt`

Las bases creadas antes de incorporar la fecha de entrega no tienen la columna `Repairs.DeliveredAt`, y la aplicación no la añade al arrancar. Si se despliega sin ella, las pantallas que consultan reparaciones responden con un error 500. Hazlo **antes** de desplegar; la versión anterior de la aplicación sigue funcionando con la columna añadida.

1. Crea una copia de seguridad:

   ```bash
   gcloud sql backups create --instance=g3-aspnet-pg --project=<PROJECT_ID>
   ```

2. En la consola de Google Cloud, abre **Cloud SQL Studio** sobre `g3-aspnet-pg` y entra en la base `g3_aspnet` con el usuario `g3_app`, que es quien crea las tablas. Su contraseña está en el secreto `g3-aspnet-db-connection`.
3. Ejecuta:

   ```sql
   ALTER TABLE "Repairs" ADD COLUMN IF NOT EXISTS "DeliveredAt" timestamp with time zone NULL;
   ```

Las reparaciones entregadas antes del cambio quedan sin fecha de entrega.

### 2. Construir y desplegar con Cloud Build

Desde la raíz del repositorio:

```bash
gcloud builds submit --config cloudbuild.yaml .
```

Cloud Build compila la imagen con BuildKit reutilizando caché de Artifact Registry, sube una etiqueta inmutable (`$BUILD_ID`) y despliega una nueva revisión en Cloud Run con `Database__Provider=PostgreSQL` y `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.

### 3. Crear el primer administrador

Al igual que en Docker local, `SeedData__Enabled` permanece en `false` en producción. Para crear el primer administrador tras el primer despliegue, actualiza temporalmente el servicio con las variables `AdminAccount__*`, inicia sesión, activa la 2FA y retíralas de inmediato:

```bash
read -rs ADMIN_PASS
gcloud run services update g3-aspnet \
  --region=europe-southwest1 \
  --update-env-vars="AdminAccount__UserName=gestor,AdminAccount__Email=gestor@example.com,AdminAccount__Password=${ADMIN_PASS}"
unset ADMIN_PASS

# Tras iniciar sesión y activar la 2FA, elimina las credenciales de la configuración del servicio:
gcloud run services update g3-aspnet \
  --region=europe-southwest1 \
  --remove-env-vars="AdminAccount__UserName,AdminAccount__Email,AdminAccount__Password"
```

### 4. Comprobación, control de costes y rollback

- **Comprobación de salud**:
  - `GET https://<url-cloud-run>/health/live` → `200 OK` (liveness).
  - `GET https://<url-cloud-run>/health/ready` → `200 OK` (verifica conexión a Cloud SQL PostgreSQL).
- **Pausar Cloud SQL cuando no se use** (reduce costes fuera de demos):
  ```bash
  gcloud sql instances patch g3-aspnet-pg --activation-policy=NEVER
  # Para reactivarla:
  gcloud sql instances patch g3-aspnet-pg --activation-policy=ALWAYS
  ```
- **Rollback instantáneo en Cloud Run**:
  ```bash
  gcloud run revisions list --service=g3-aspnet --region=europe-southwest1
  gcloud run services update-traffic g3-aspnet --region=europe-southwest1 --to-revisions=<REVISION_ANTERIOR>=100
  ```

## Limitaciones

**Antes de un uso en producción, revisa estos puntos.**

- **Esquema.** La aplicación no aplica migraciones de EF Core al arrancar (usa `EnsureCreatedAsync`). Una versión que cambie las entidades no actualiza automáticamente tablas ya creadas; consulta [Base de datos](base-de-datos-y-migraciones.md#migraciones).
- **Límite de peticiones (Rate Limiter).** El limitador de `/account/login` es en memoria por instancia. Con `max-instances > 1`, cada instancia mantiene su propio contador.
- **SQLite en local.** En despliegues locales con SQLite (sin Cloud SQL), el contenedor sigue siendo de una sola instancia y requiere volúmenes persistentes y proxy HTTPS.

Para ejecutar la aplicación sin Docker, consulta [Primeros pasos](primeros-pasos.md).
