# TALLER .NET

Aplicación web del Grupo 3 para gestionar un taller mecánico. El personal registra vehículos y reparaciones, asigna mecánicos y controla el stock. Cada cliente puede consultar el estado y el coste de los trabajos de sus vehículos. Es un proyecto formativo.

[![Estado de la integración continua](https://github.com/certidevs/g3_aspnet/actions/workflows/build-and-test.yml/badge.svg?branch=main)](https://github.com/certidevs/g3_aspnet/actions/workflows/build-and-test.yml)

## Ejecutar en local

Necesitas Git y el kit de desarrollo (SDK) de .NET 10 que admite [`global.json`](global.json). El perfil local usa SQLite.

**Con los ajustes de desarrollo, cada arranque elimina y recrea la base configurada.** Usa una base dedicada a la demo.

Abre una terminal en la carpeta donde quieras descargar el proyecto y ejecuta:

```bash
git clone https://github.com/certidevs/g3_aspnet.git
cd g3_aspnet
dotnet restore G3AspNet.sln
dotnet run --project G3AspNet.csproj --launch-profile http
```

Abre <http://localhost:5107>. Si ves la portada del taller, la aplicación funciona. En el [recorrido de demostración](docs/demo.md), el mecánico crea una reparación y añade una pieza. El taller ve el descuento de stock y el cliente consulta el coste desde su propia cuenta.

## Compilar y probar

Desde la raíz, después de restaurar las dependencias:

```bash
dotnet build G3AspNet.sln -c Release --no-restore
dotnet test G3AspNet.sln -c Release --no-build
```

Las pruebas han pasado si el resumen final indica `Con error: 0` (en inglés, `Failed: 0`) y el comando termina sin errores.

## Documentación

| Quiero… | Por dónde empezar |
|---|---|
| Ejecutar por primera vez | [Primeros pasos](docs/primeros-pasos.md), [configuración](docs/configuracion.md) y [problemas frecuentes](docs/problemas-frecuentes.md) |
| Usar el taller | [Guías por rol](docs/guias-por-rol/README.md), [guía funcional](docs/guia-funcional.md), [permisos por rol](docs/autenticacion-y-roles.md) y [pruebas manuales](docs/guia-pruebas-web.md) |
| Presentar el proyecto | [Demo en directo](docs/demo.md), [guion de 9 diapositivas](docs/guion-9-diapositivas-adecco.md) y [material de presentación](docs/presentacion-adecco.md) |
| Desarrollar | [Arquitectura MVC](docs/arquitectura.md), [controladores y vistas](docs/controladores-y-vistas.md), [modelo de datos](docs/diagrama-er.md), [reparaciones](docs/documentacion-tecnica-reparaciones.md) y [sistema de diseño](DESIGN.md) |
| Desplegar | [Guía de producción sin tecnicismos](docs/guia-produccion.md), [Docker y Google Cloud](docs/despliegue.md), [persistencia y migraciones](docs/base-de-datos-y-migraciones.md) y [observabilidad](docs/observabilidad.md) |
| Contribuir | [Flujo de trabajo](CONTRIBUTING.md), [IDE](docs/IDE-SETUP.md), [dependencias](docs/DEPENDENCIAS.md) y [pruebas e integración continua](docs/testing-y-ci.md) |
| Consultar el historial | [Planificación](docs/planning.md), [informe de Identity del 16 de noviembre](docs/informe-identity-y-roles.md) y [pulido visual](docs/uiux.md) |

ASP.NET Core MVC sirve las vistas Razor. Identity gestiona las cuentas y EF Core accede a SQLite o PostgreSQL según la configuración. Las cuentas de ejemplo están destinadas a una instalación local aislada.

## Equipo

Grupo 3:

- Iván López ([irilopa](https://github.com/irilopa))
- Rafa Gamero ([Rafa-Gamero](https://github.com/Rafa-Gamero))
- Ricardo Horcajo ([ricardohsm1996](https://github.com/ricardohsm1996))
- Rubén García ([rubogar](https://github.com/rubogar))

Con aportaciones de los mentores Alan Sastre ([alansastre](https://github.com/alansastre)) y María del Olmo ([mariadelolmo-cdevs](https://github.com/mariadelolmo-cdevs)).

## Licencia

El repositorio no tiene un archivo de licencia general. Las licencias de los componentes de terceros se conservan con sus recursos.
