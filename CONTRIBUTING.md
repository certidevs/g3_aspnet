# Guía de contribución

Esta guía describe el proceso para proponer cambios, preparar una rama, validar el código y abrir una pull request en TALLER .NET. El objetivo es mantener un historial claro, cambios revisables y una documentación coherente con la aplicación.

## Contenido

- [Antes de empezar](#antes-de-empezar)
- [Comunicar problemas y mejoras](#comunicar-problemas-y-mejoras)
- [Flujo de trabajo](#flujo-de-trabajo)
- [Commits y pull requests](#commits-y-pull-requests)
- [Compilación, pruebas e integración continua](#compilación-pruebas-e-integración-continua)
- [Reglas de código](#reglas-de-código)
- [Cambios en el modelo de datos](#cambios-en-el-modelo-de-datos)
- [Documentación](#documentación)
- [Wiki](#wiki)

## Antes de empezar

1. Revisa los issues abiertos para evitar duplicar trabajo.
2. Comprueba el [README](README.md) y la [guía de primeros pasos](docs/primeros-pasos.md) para preparar el entorno.
3. Limita cada contribución a una tarea concreta. Si una modificación requiere decisiones de arquitectura o afecta a varias áreas, coméntala antes de implementarla.
4. Coordina con la persona responsable antes de modificar entidades, controladores o vistas que estén asignadas a otra persona.

## Comunicar problemas y mejoras

Usa los [issues del proyecto](https://github.com/certidevs/g3_aspnet/issues) para registrar incidencias o proponer cambios.

Una incidencia útil debe incluir:

- El commit o la versión afectados.
- El entorno en el que se reproduce.
- Los pasos necesarios para reproducirla.
- El resultado observado y el resultado esperado.
- Registros, capturas o pruebas relevantes, siempre que no contengan información sensible.

Para una mejora, explica la necesidad, el comportamiento propuesto y un ejemplo de uso. No incluyas credenciales, datos personales ni detalles sensibles de seguridad en un informe público.

## Flujo de trabajo

Cada tarea se desarrolla en una rama independiente y se integra en `main` mediante una pull request. El diagrama también está disponible en [`flujo-ramas-pull-request.excalidraw`](flujo-ramas-pull-request.excalidraw).

```mermaid
flowchart LR
    A["1. Actualizar main<br/>git switch main<br/>git pull"] --> B["2. Crear una rama<br/>git switch -c mi-rama"]
    B --> C["3. Implementar<br/>y validar"]
    C --> D["4. Crear commits<br/>pequeños y claros"]
    D --> E["5. Subir la rama"]
    E --> F["6. Abrir pull request<br/>mi-rama → main"]
    F --> G["7. Revisar y fusionar"]
    G --> H["8. Actualizar main<br/>y borrar la rama"]
```

### Crear una rama

Actualiza primero la rama principal y crea la rama de trabajo desde ella:

```bash
git switch main
git pull
git switch -c nombre-de-la-rama
```

Usa nombres breves y descriptivos. Estos son algunos patrones recomendados:

- `feat/descripcion-corta`
- `fix/descripcion-del-error`
- `docs/descripcion-del-cambio`
- `test/area-cubierta`

### Implementar y confirmar los cambios

Trabaja con unidades pequeñas y comprueba el resultado antes de confirmar:

```bash
git add -- ruta/al/archivo
git commit -m "feat: descripción breve"
```

Consulta [Cambios en el modelo de datos](#cambios-en-el-modelo-de-datos) y [Documentación](#documentación) cuando el cambio afecte a esas áreas.

### Sincronizar con `main`

Si `main` avanza mientras trabajas, incorpora sus cambios antes de abrir la pull request para resolver posibles conflictos en la rama:

```bash
git switch main
git pull
git switch nombre-de-la-rama
git merge main
```

### Subir la rama y limpiar el repositorio local

```bash
git push -u origin nombre-de-la-rama
```

Después de aprobar y fusionar la pull request, bórrala en GitHub y actualiza el repositorio local:

```bash
git switch main
git pull
git branch -d nombre-de-la-rama
```

## Commits y pull requests

### Mensajes de commit

El historial sigue prefijos al estilo Conventional Commits. Escribe mensajes en indicativo, breves y centrados en el cambio realizado.

| Prefijo | Uso |
|---|---|
| `feat:` | Nueva funcionalidad. |
| `fix:` | Corrección de un defecto. |
| `docs:` | Cambios exclusivos de documentación. |
| `test:` | Incorporación o mejora de pruebas. |
| `refactor:` | Reorganización sin cambiar el comportamiento. |
| `chore:` | Tareas de mantenimiento o configuración. |

Ejemplos:

```text
feat: permite descargar la factura de una reparación
fix: evita descontar stock dos veces
docs: amplía la guía de contribución
```

### Preparar una pull request

Antes de solicitar revisión, comprueba que:

- La rama contiene solo los cambios relacionados con la tarea.
- La compilación y las pruebas pasan en local.
- Los cambios de comportamiento tienen pruebas adecuadas.
- La interfaz y la documentación siguen las convenciones del repositorio.
- La pull request explica qué cambia, por qué y cómo se ha validado.
- Las migraciones, cambios de configuración y pasos manuales están indicados cuando corresponda.

Abre la pull request hacia `main`. Si el cambio tiene impacto visual, añade capturas que permitan comparar el antes y el después.

## Compilación, pruebas e integración continua

Ejecuta la restauración, compilación y pruebas desde la raíz del repositorio:

```bash
dotnet restore G3AspNet.sln
dotnet build G3AspNet.sln
dotnet test G3AspNet.sln
```

Cada pull request hacia `main` activa el workflow [`build-and-test.yml`](.github/workflows/build-and-test.yml). El proceso restaura la solución, compila en Release y ejecuta las pruebas. Reprodúcelo antes de solicitar revisión:

```bash
dotnet restore G3AspNet.sln
dotnet build G3AspNet.sln --configuration Release --no-restore
dotnet test G3AspNet.sln --configuration Release --no-build --verbosity normal
```

La [guía de pruebas e integración continua](docs/testing-y-ci.md) explica la cobertura, la ejecución selectiva y el entorno de las pruebas de integración.

## Reglas de código

### Estructura y estilo

- Alinea los espacios de nombres con las carpetas y la raíz `G3AspNet`.
- Usa tipos de referencia anulables, `using` implícitos, espacios de nombres de archivo y sangría de cuatro espacios, según [`.editorconfig`](.editorconfig).
- Mantén los controladores simples: usa view models, comprueba `ModelState.IsValid` en los formularios y delega en `UserService` la lógica reutilizable de cuentas y usuarios.

### Seguridad y autorización

- Usa `RoleNames` en lugar de repetir nombres de rol como texto.
- Obtén el identificador del usuario autenticado con `ClaimsPrincipalExtensions.GetRequiredUserId()`.
- Mantén la autenticación obligatoria por defecto; usa `[AllowAnonymous]` solo en acciones públicas.
- Restringe por rol mediante las políticas de `PolicyNames` y comprueba el acceso a cada registro con `IAuthorizationService` y `WorkshopOperations`.
- Aplica a los listados el mismo filtro de visibilidad que al detalle.
- Exige `confirmClosed` en toda acción que modifique una reparación cerrada.

### Datos y concurrencia

- Marca como token de concurrencia cualquier valor que se lea, calcule y vuelva a escribirse, como el stock.
- Guarda las fechas en UTC y conviértelas a hora local para mostrarlas.
- Configura explícitamente las relaciones y su comportamiento `OnDelete`.
- Antes de modificar una entidad compartida, avisa a quien la mantiene y acuerda el cambio.

## Cambios en el modelo de datos

Sigue el [procedimiento para modificar el modelo](docs/base-de-datos-y-migraciones.md#cambiar-el-modelo). Un cambio completo debe contemplar:

- La entidad y sus campos.
- Las relaciones y el comportamiento `OnDelete`.
- La configuración del contexto y la migración de PostgreSQL.
- Los datos de ejemplo y las pruebas.
- El diagrama ER y la documentación afectada.

La configuración local recrea SQLite al arrancar. Si el cambio afecta a datos existentes, explica en la pull request el impacto, la estrategia de migración y la validación realizada.

## Documentación

Actualiza la documentación junto con el cambio que modifica el comportamiento del sistema. Usa esta tabla para localizar el documento principal:

| Tipo de cambio | Documentación relacionada |
|---|---|
| Presentación, mensaje externo o diapositivas | [Presentación externa](docs/presentacion-adecco.md), [guion de 45 minutos](docs/guion-presentacion-adecco.md), [guion de 9 diapositivas](docs/guion-9-diapositivas-adecco.md), [esquema de diapositivas](docs/diapositivas-presentacion-adecco.md) y [Marp](docs/diapositivas-presentacion-adecco.marp.md) |
| Permisos o reglas de negocio | [Guía funcional](docs/guia-funcional.md), [guías por rol](docs/guias-por-rol/README.md) y [pruebas manuales](docs/guia-pruebas-web.md) |
| Entidades, campos o enums | [Modelo de datos](docs/diagrama-er.md) |
| Cuentas o datos de ejemplo | [Demostración](docs/demo.md) |
| Arquitectura, controladores o vistas | [Arquitectura](docs/arquitectura.md) y [controladores y vistas](docs/controladores-y-vistas.md) |
| Configuración, base de datos o despliegue | [Configuración](docs/configuracion.md), [base de datos y migraciones](docs/base-de-datos-y-migraciones.md), [despliegue](docs/despliegue.md) y [guía de producción](docs/guia-produccion.md) |
| Registros, trazas o métricas | [Observabilidad](docs/observabilidad.md) |
| Estilos, colores o componentes visuales | [Sistema de diseño](DESIGN.md) |
| Ejecución, pruebas o integración continua | [Primeros pasos](docs/primeros-pasos.md) y [pruebas e integración continua](docs/testing-y-ci.md) |
| Dependencias | [Dependencias](docs/DEPENDENCIAS.md) |
| Módulo de reparaciones | [Documentación técnica](docs/documentacion-tecnica-reparaciones.md) |
| Configuración, ejecución o estructura general | [README](README.md) |

## Wiki

La [wiki del proyecto](https://github.com/certidevs/g3_aspnet/wiki) se genera a partir de los documentos versionados en el repositorio. El workflow [`sync-wiki.yml`](.github/workflows/sync-wiki.yml) la actualiza cuando llegan a `main` cambios en `README.md`, `CONTRIBUTING.md` o `docs/`.

- No edites la wiki directamente: sus cambios se sobrescribirán. Modifica el documento fuente del repositorio.
- Para publicar un documento nuevo, añádelo al diccionario `PAGES` de [`scripts/build-wiki.py`](scripts/build-wiki.py).
- Un documento eliminado del repositorio no se elimina automáticamente de la wiki; bórralo allí de forma manual.
