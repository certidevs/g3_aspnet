# Configuración

La configuración se carga desde `appsettings.json` y, en desarrollo, `appsettings.Development.json`. Los perfiles `http` y `https` de `Properties/launchSettings.json` seleccionan `Development` al ejecutarse localmente.

Documentos relacionados: [Primeros pasos](primeros-pasos.md) · [Autenticación y roles](autenticacion-y-roles.md) · [Despliegue](despliegue.md).

## Claves utilizadas

| Clave o variable | Uso |
|---|---|
| `Database:Provider` | Por defecto, `Sqlite`. Usa `PostgreSQL` o `Postgres` para activar Npgsql. |
| `ConnectionStrings:DefaultConnection` | Ruta del archivo SQLite o cadena de conexión PostgreSQL. En local se usa `App_Data/g3.db`. |
| `Database:RecreateOnStartup` | Borra y recrea la base al arrancar. `false` en `appsettings.json` y en la imagen Docker; `true` en `Development`. |
| `SeedData:Enabled` | Activa la carga de cuentas y datos demo al arrancar (`false` en `appsettings.json` y en `Dockerfile`; `true` en `Development` y en el despliegue de Cloud Run). Los roles se crean siempre. |
| `SeedData:Profile` | `Development` (por defecto) carga las cuentas locales básicas si no existe ningún usuario; `Production` carga el conjunto realista completo si aún no hay vehículos ni reparaciones (incluso si ya existe un administrador). |
| `SeedData:Password` | Contraseña personalizada opcional cuando `SeedData:Profile=Production` (por ejemplo, `SeedData__Password` desde Secret Manager). Si se deja vacía, se usa la contraseña demo por defecto definida en `ProductionDemoSeed`. |
| `AdminAccount:UserName`, `AdminAccount:Email`, `AdminAccount:Password` | Crean el [administrador inicial](base-de-datos-y-migraciones.md#administrador-inicial). No los guardes en archivos versionados. |
| `FileUploads:Images:MaxFileSizeBytes` | Límite global del tamaño de una imagen subida. |
| `FileUploads:Images:AllowedExtensions` | Extensiones permitidas por defecto para las imágenes. |
| `FileUploads:Images:Vehicles:MaxFileSizeBytes`, `AllowedExtensions` | Sobrescritura opcional de tamaño máximo y extensiones permitidas específicamente para las imágenes de vehículos (`ImageFolder.Vehicles`; también admite `Avatars`). |
| `Invoice:VatRate` | Porcentaje de IVA que se suma en la factura. |
| `Invoice:IssuerName`, `IssuerTaxId`, `IssuerAddress`, `IssuerPhone`, `IssuerEmail`, `IssuerRegistry` | Datos del taller que aparecen en la factura; los vacíos no se imprimen. |
| `Invoice:PaymentMethod`, `Iban`, `PaymentTermsDays` | Forma de pago, IBAN (sin IBAN no se imprime el bloque «Datos de pago») y días hasta el vencimiento (0 = a la entrega). |
| `Invoice:FooterNote` | Texto legal del pie de la factura (garantía, RGPD). Vacío para omitirlo. |
| `Dashboard:DiasRetraso` | Días que puede llevar abierta una reparación antes de marcarse con retraso. Por defecto, 5. |
| `Taller:Telefono`, `Taller:WhatsApp`, `Taller:Direccion`, `Taller:MapaUrl` | Contacto que ve una cuenta sin vehículos. Lo vacío no se muestra; sin `MapaUrl` se busca la dirección en Google Maps. WhatsApp necesita el prefijo internacional. |
| `Taller:Horario` | Filas del horario: `Etiqueta`, `Dias` (nombres en inglés), `Abre` y `Cierra` (`HH:mm`). Sin horas, esos días figura como cerrado. No admite horarios que pasen de medianoche. |
| `Taller:Festivos` | Fechas de cierre (`AAAA-MM-DD`). |
| `Logging:LogLevel` | Niveles de registro de la aplicación y de ASP.NET Core. |
| `Observability:ServiceName` | Nombre del servicio en trazas, métricas y registros. Por defecto, `g3-aspnet`. |
| `Observability:LogFormat` | `Simple` (por defecto) o `GoogleCloud`, que escribe cada registro en una línea JSON para Cloud Logging. `appsettings.Production.json` usa `GoogleCloud`. |
| `Observability:GoogleCloudProjectId` | Proyecto de Google Cloud con el que se enlazan los registros y las trazas. |
| `Observability:OtlpLogs` | Envía también los registros por OTLP cuando hay destino. Por defecto, `true`. |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Destino del protocolo de OpenTelemetry (OTLP). Sin esta variable no se exporta nada. Consulta [Observabilidad](observabilidad.md). |
| `AllowedHosts` | Configuración estándar de hosts permitidos. |
| `ASPNETCORE_ENVIRONMENT` | Selecciona el entorno de ejecución; los perfiles locales usan `Development`. |
| `ASPNETCORE_HTTP_PORTS` | Puertos HTTP en el contenedor; el Dockerfile fija `8080`. |

ASP.NET Core permite sustituir claves de configuración con variables de entorno usando `__` en lugar de `:`. Por ejemplo, la clave `SeedData:Enabled` corresponde al nombre `SeedData__Enabled`; esta guía no incluye valores de configuración ni cadenas de conexión.

## Valores fijados en el código

La zona horaria del taller es `Europe/Madrid` ([`WorkshopClock`](../Services/WorkshopClock.cs)).

Estas opciones no se leen de la configuración; están en [`Program.cs`](../Program.cs): reglas de contraseña, bloqueo de cuentas, cookie, intervalo de revalidación de sesión y límite de peticiones. Sus valores están en [Autenticación y roles](autenticacion-y-roles.md).

## Secretos y archivos locales

No se ha configurado `dotnet user-secrets` en el proyecto (no hay `UserSecretsId`). `appsettings.Development.json` activa la recreación de la base y los datos demo, y ajusta los niveles de logging. No añadas contraseñas, tokens ni valores sensibles a archivos versionados o a la wiki; usa un gestor de secretos apropiado al entorno cuando sea necesario.

Para comprender el impacto de `SeedData:Enabled` y el comportamiento al arrancar, consulta [Base de datos y migraciones](base-de-datos-y-migraciones.md).
