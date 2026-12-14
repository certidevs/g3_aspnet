# Despliegue

El repositorio incluye un `Dockerfile` en varias etapas (multi-stage): restaura y publica con la imagen SDK de .NET 10 y ejecuta el resultado con el entorno de ejecución de ASP.NET Core 10.

Documentos relacionados: [Guía de producción sin tecnicismos](guia-produccion.md) · [Configuración](configuracion.md) · [Base de datos y migraciones](base-de-datos-y-migraciones.md) · [Problemas frecuentes](problemas-frecuentes.md).

## Ejecutar con Docker

Desde la raíz del repositorio:

```bash
docker build --pull -t g3-aspnet .
```

`--pull` descarga los últimos parches de las imágenes base.

### Demo en local

Con los datos de ejemplo activados, publica el puerto solo en tu equipo (`127.0.0.1`), como hace este comando:

```bash
docker run --rm -p 127.0.0.1:8080:8080 -e SeedData__Enabled=true g3-aspnet
```

Abre <http://localhost:8080> y comprueba que <http://localhost:8080/health/ready> devuelve `Healthy`. Las cuentas están en [Demostración](demo.md).

### Detrás de un proxy con HTTPS

`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` hace que la aplicación acepte las cabeceras `X-Forwarded-For` y `X-Forwarded-Proto` **de cualquier origen**. Antes de empezar, comprueba que el contenedor solo es accesible a través del proxy.

1. Define el administrador inicial. Sustituye `gestor` y `gestor@example.com` por tus valores. `read -rs` pide la contraseña sin mostrarla y evita que quede en el historial de la terminal:

   ```bash
   export AdminAccount__UserName=gestor
   export AdminAccount__Email=gestor@example.com
   read -rs AdminAccount__Password && export AdminAccount__Password
   ```

2. Arranca el contenedor:

   ```bash
   docker run -d --name g3-aspnet --restart unless-stopped \
     -p 127.0.0.1:8080:8080 \
     -e AdminAccount__UserName -e AdminAccount__Email -e AdminAccount__Password \
     -e ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
     -e TZ=Europe/Madrid \
     --read-only --tmpfs /tmp \
     --cap-drop=ALL --security-opt=no-new-privileges \
     -v g3-data:/app/App_Data \
     -v g3-avatars:/app/wwwroot/uploads/avatars \
     -v g3-vehicles:/app/wwwroot/uploads/vehicles \
     g3-aspnet
   ```

   Con `--read-only`, solo admiten escritura `/tmp` y las carpetas montadas como volumen.

3. Comprueba que `docker ps` muestra el contenedor como `healthy` (puede tardar unos 30 s) y entra a través del proxy con la cuenta del administrador.
4. Activa la verificación en dos pasos (2FA) de esa cuenta.
5. Elimina el contenedor y créalo de nuevo con el mismo comando, pero sin las tres variables `AdminAccount__*`: cualquiera con acceso a Docker puede leerlas con `docker inspect`. Los volúmenes conservan los datos.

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
| Carpetas con escritura | `/app/App_Data`, `/app/wwwroot/uploads/avatars`, `/app/wwwroot/uploads/vehicles` y las claves de Data Protection |
| Comprobación de salud | Consulta `/health/live` cada 30 segundos (y `/health/ready` verifica la conexión a la base de datos) |
| Claves de Data Protection | Persistidas en la tabla `DataProtectionKeys` de la base de datos |
| Excluido | `tests/`, `docs/`, `scripts/`, `cloudbuild.yaml`, archivos de npm y de herramientas, y bases de datos locales |

## Despliegue en Google Cloud Platform (Cloud Run + Cloud SQL + Cloud Storage)

![Arquitectura de TALLER .NET en producción: el navegador entra por HTTPS a Cloud Run, que usa Cloud SQL PostgreSQL, Cloud Storage y Secret Manager; GitHub publica las versiones con Cloud Build y Artifact Registry. Todo está en la región de Madrid de Google Cloud](img/arquitectura-gcp-taller.jpg)

> Para una explicación general orientada a presentación y equipo sin jerga técnica, consulta la [Guía de funcionamiento en producción](guia-produccion.md).

El repositorio incluye el aprovisionamiento inicial ([`scripts/gcp-setup.sh`](../scripts/gcp-setup.sh)) y la canalización de construcción y despliegue ([`cloudbuild.yaml`](../cloudbuild.yaml)) para ejecutar el contenedor en **Google Cloud Run (Gen2)** en la región `europe-southwest1` (Madrid) con persistencia real:

| Componente | Servicio GCP | Propósito |
|---|---|---|
| Registro de imágenes | Artifact Registry (`g3-aspnet`) | Almacena imágenes inmutables por `BUILD_ID` con política de limpieza (últimas 5 versiones) |
| Ejecución | Cloud Run Gen2 (`g3-aspnet`) | HTTPS automático, escalado a 0 (`min-instances=0`, `max-instances=3`) y usuario sin privilegios |
| Base de datos | Cloud SQL PostgreSQL 16 (`g3-aspnet-pg`) | Persistencia transaccional y claves de Data Protection, conectado por un socket Unix cifrado (Cloud SQL Auth Proxy) |
| Avatares | Cloud Storage (`<PROJECT_ID>-g3-avatars`) | Montado como volumen GCS FUSE en `/app/wwwroot/uploads/avatars`, sin acceso público directo |
| Fotos de vehículos | Cloud SQL (tabla `StoredImages`) | Las fotos subidas se guardan también en la base, así no se pierden al reiniciar o desplegar. Las fotos de ejemplo (`demo-*.jpg`) van dentro de la imagen Docker |
| Secretos | Secret Manager (`g3-aspnet-db-connection`, `g3-aspnet-demo-password`) | Inyecta `ConnectionStrings__DefaultConnection` y `SeedData__Password` al arrancar, sin exponer contraseñas en git ni en logs |
| Identidad | Cuenta de servicio `g3-aspnet-run` | Mínimo privilegio (`cloudsql.client`, `storage.objectUser` en el bucket y `secretmanager.secretAccessor` en los secretos) |

### 1. Aprovisionamiento inicial (una sola vez)

Autentica `gcloud` y comprueba el identificador del proyecto de destino. El script crea recursos facturables en ese proyecto:

```bash
gcloud config get-value project
bash scripts/gcp-setup.sh
```

El script se puede repetir sin efectos duplicados: habilita las API necesarias, crea Artifact Registry, el bucket de avatares, la instancia de Cloud SQL PostgreSQL 16 (`db-f1-micro`), la base de datos `g3_aspnet`, el usuario `g3_app`, guarda la cadena de conexión en Secret Manager y asigna los permisos mínimos a la cuenta de servicio y a Cloud Build.

### Esquema de la base de datos

La aplicación aplica las migraciones al arrancar; no hay que ejecutar SQL a mano. Una base creada antes de las migraciones se adopta sola en el primer arranque (ver [Base de datos y migraciones](base-de-datos-y-migraciones.md#migraciones)). Antes de desplegar un cambio de esquema, crea una copia:

```bash
gcloud sql backups create --instance=g3-aspnet-pg --project="$(gcloud config get-value project)"
```

### 2. Construir y desplegar con Cloud Build

Desde la raíz del repositorio:

```bash
gcloud builds submit --config cloudbuild.yaml .
```

Cloud Build compila la imagen con BuildKit reutilizando caché de Artifact Registry, sube una etiqueta inmutable (`$BUILD_ID`) y despliega una nueva revisión en Cloud Run con `Database__Provider=PostgreSQL` y `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.

### 3. Datos demo realistas en producción y administrador

`cloudbuild.yaml` despliega con `SeedData__Enabled=true` y `SeedData__Profile=Production`. Si la base aún no contiene vehículos ni reparaciones (aunque ya exista tu cuenta `Admin` previa), al arrancar se cargan automáticamente las 12 cuentas realistas, 13 vehículos con matrículas españolas DGT, 18 recambios OEM y 24 órdenes de trabajo junto con los datos fiscales y de contacto de `appsettings.Production.json`. Por defecto las cuentas usan `ProductionDemoSeed.DefaultPassword`. Si existe el secreto `g3-aspnet-demo-password`, que `scripts/gcp-setup.sh` puede crear, usan ese valor.

Para consultar la contraseña generada para las cuentas demo de producción (listadas en [Demostración](demo.md#cuentas-realistas-de-producción)):

```bash
gcloud secrets versions access latest --secret=g3-aspnet-demo-password --project="$(gcloud config get-value project)"
```

Si prefieres operar sin datos demo, despliega o actualiza el servicio con `SeedData__Enabled=false` y define el primer administrador mediante `AdminAccount__UserName`, `AdminAccount__Email` y `AdminAccount__Password` desde Secret Manager. Tras verificar el acceso y activar 2FA, retira las tres variables `AdminAccount__*`.

### 4. Comprobación, control de costes y vuelta atrás

- **Comprobación de salud**:
  - `GET https://<url-cloud-run>/health/live` → `200 OK` (el proceso responde).
  - `GET https://<url-cloud-run>/health/ready` → `200 OK` (verifica conexión a Cloud SQL PostgreSQL).
- **Pausar Cloud SQL cuando no se use** (reduce costes fuera de las demos). Mientras esté pausada, la aplicación no puede acceder a la base:
  ```bash
  gcloud sql instances patch g3-aspnet-pg --activation-policy=NEVER
  # Para reactivarla:
  gcloud sql instances patch g3-aspnet-pg --activation-policy=ALWAYS
  ```
- **Volver a una revisión anterior de Cloud Run**. Sustituye `REVISION_ANTERIOR` por un nombre de la lista:
  ```bash
  gcloud run revisions list --service=g3-aspnet --region=europe-southwest1
  gcloud run services update-traffic g3-aspnet --region=europe-southwest1 --to-revisions="${REVISION_ANTERIOR:?Define el nombre de la revisión}=100"
  ```

## Limitaciones

**Antes de un uso en producción, revisa estos puntos.**

- **Esquema.** PostgreSQL aplica las migraciones al arrancar. SQLite conserva las tablas existentes sin actualizarlas. Al devolver tráfico a una revisión anterior, la base mantiene el esquema ya aplicado. Consulta [Migraciones](base-de-datos-y-migraciones.md#migraciones).
- **Límite de peticiones.** El limitador de `/account/login` guarda su contador en la memoria de cada instancia. Con `max-instances > 1`, cada instancia mantiene su propio contador.
- **SQLite en local.** En despliegues locales con SQLite (sin Cloud SQL), el contenedor sigue siendo de una sola instancia y requiere volúmenes persistentes y proxy HTTPS.

Para ejecutar la aplicación sin Docker, consulta [Primeros pasos](primeros-pasos.md).
