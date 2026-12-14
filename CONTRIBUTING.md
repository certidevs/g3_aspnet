# Guía de contribución

Cómo trabajar en el repositorio: ramas, commits, pull requests y reglas de código.

## Comunicar un problema o proponer una mejora

En los [issues del proyecto](https://github.com/certidevs/g3_aspnet/issues), indica la versión o commit, el entorno, los pasos y el resultado esperado y observado. Para una mejora, describe la necesidad y un ejemplo. Omite credenciales, datos personales y detalles sensibles de seguridad en informes públicos.

## Flujo de trabajo

Una tarea, una rama. Los cambios llegan a `main` mediante pull request.
El flujo está dibujado en [`flujo-ramas-pull-request.excalidraw`](flujo-ramas-pull-request.excalidraw).

```mermaid
flowchart LR
    A["0. main al día<br/>git switch main<br/>git pull"] --> B["1. Crear rama<br/>git switch -c mi-rama"]
    B --> C["2. Trabajar y commit"]
    C --> D["3. Subir la rama<br/>git push -u origin mi-rama"]
    D --> E["4. Abrir pull request<br/>mi-rama → main"]
    E --> F["5. Revisión y merge"]
    F --> G["6. Volver a main<br/>y borrar la rama"]
```

### Pasos

1. Actualiza `main`:

   ```bash
   git switch main
   git pull
   ```

2. Crea tu rama desde `main`:

   ```bash
   git switch -c nombre-de-la-rama
   ```

3. Trabaja con commits pequeños:

   ```bash
   git add -- ruta/al/archivo
   git commit -m "feat: descripción breve"
   ```

4. Sube la rama:

   ```bash
   git push -u origin nombre-de-la-rama
   ```

5. Abre una pull request hacia `main` en GitHub.
6. Espera la revisión y la aprobación.
7. Fusiona la pull request y borra la rama en GitHub.
8. Limpia en local:

   ```bash
   git switch main
   git pull
   git branch -d nombre-de-la-rama
   ```

### Si `main` avanza mientras trabajas

Hazlo antes de abrir la pull request, para resolver los conflictos en tu rama:

```bash
git switch main
git pull
git switch nombre-de-la-rama
git merge main
```

## Mensajes de commit

El historial usa prefijos al estilo Conventional Commits, como `feat:` y `docs:`.
Escribe un mensaje breve que explique qué cambia.

## Integración continua (CI)

Cada pull request hacia `main` ejecuta el flujo de trabajo (workflow) [`build-and-test.yml`](.github/workflows/build-and-test.yml).
Restaura, compila en Release y lanza las pruebas. Comprueba que pasa antes de pedir revisión.

Para reproducirlo en local:

```bash
dotnet restore G3AspNet.sln
dotnet build G3AspNet.sln --configuration Release --no-restore
dotnet test G3AspNet.sln --configuration Release --no-build
```

## Reglas de código

- Los espacios de nombres siguen las carpetas, con la raíz `G3AspNet`.
- Se usan tipos de referencia anulables, `using` implícitos, espacios de nombres de archivo y sangría de cuatro espacios. Está configurado en [`.editorconfig`](.editorconfig).
- Los controladores se mantienen simples: usa view models, comprueba `ModelState.IsValid` en los formularios y delega la lógica de cuentas en `UserService`.
- Usa `RoleNames` en lugar de escribir los nombres de rol como texto.
- Obtén el identificador del usuario con `ClaimsPrincipalExtensions.GetRequiredUserId()`.
- Toda acción exige sesión por defecto; usa `[AllowAnonymous]` solo en páginas públicas.
- Restringe por rol con las políticas de `PolicyNames` y comprueba el acceso a cada registro con `IAuthorizationService` y `WorkshopOperations`.
- Aplica en los listados el mismo filtro de visibilidad que en el detalle.
- Exige `confirmClosed` en cualquier acción que modifique una reparación cerrada.
- Si un valor se lee, se calcula y se vuelve a escribir (como el stock), márcalo como token de concurrencia.
- Guarda las fechas en UTC y muéstralas en hora local.
- Si cambias una entidad, avisa a quien la mantiene. No modifiques entidades, controladores ni vistas de otra persona sin comentarlo.

## Cambios en el modelo de datos

Sigue el [procedimiento para cambiar el modelo](docs/base-de-datos-y-migraciones.md#cambiar-el-modelo): entidad, relación y `OnDelete`, datos de ejemplo, pruebas, diagrama ER y migración PostgreSQL.

La configuración local recrea SQLite al arrancar. Si el cambio afecta a datos existentes, explica en la PR el impacto y cómo lo has probado.

## Documentación

Si cambias el comportamiento visible, actualiza el documento que corresponda:

| Cambio | Documento |
|---|---|
| Mensaje para empresas, guion o diapositivas | [Presentación externa](docs/presentacion-adecco.md), [guion de 45 minutos](docs/guion-presentacion-adecco.md), [guion de 9 diapositivas](docs/guion-9-diapositivas-adecco.md), [esquema de diapositivas](docs/diapositivas-presentacion-adecco.md), [Marp](docs/diapositivas-presentacion-adecco.marp.md) |
| Permisos o reglas de negocio | [Guía funcional](docs/guia-funcional.md), [guías por rol](docs/guias-por-rol/README.md) y [pruebas manuales](docs/guia-pruebas-web.md) |
| Entidades, campos o enums | [Modelo de datos](docs/diagrama-er.md) |
| Cuentas o datos de ejemplo | [Demostración](docs/demo.md) |
| Arquitectura, controladores o vistas | [Arquitectura](docs/arquitectura.md), [Controladores y vistas](docs/controladores-y-vistas.md) |
| Configuración, base de datos o despliegue | [Configuración](docs/configuracion.md), [Base de datos y migraciones](docs/base-de-datos-y-migraciones.md), [Despliegue](docs/despliegue.md), [Guía de producción](docs/guia-produccion.md) |
| Logs, trazas o métricas | [Observabilidad](docs/observabilidad.md) |
| Estilos, colores o componentes visuales | [Sistema de diseño](DESIGN.md) |
| Ejecución, pruebas o integración continua | [Primeros pasos](docs/primeros-pasos.md), [Pruebas e integración continua](docs/testing-y-ci.md) |
| Paquetes | [Dependencias](docs/DEPENDENCIAS.md) |
| Módulo de reparaciones | [Documentación técnica](docs/documentacion-tecnica-reparaciones.md) |
| Configuración, ejecución o estructura | [README](README.md) |

## Wiki

La [wiki del proyecto](https://github.com/certidevs/g3_aspnet/wiki) se genera a partir de estos documentos.
El workflow [`sync-wiki.yml`](.github/workflows/sync-wiki.yml) la actualiza en cada cambio de `README.md`, `CONTRIBUTING.md` o `docs/` que llegue a `main`.

- No edites la wiki a mano: los cambios se sobrescriben. Edita el archivo del repositorio.
- Para publicar un documento nuevo, añádelo al diccionario `PAGES` de [`scripts/build-wiki.py`](scripts/build-wiki.py).
- Un documento eliminado del repositorio no se borra de la wiki. Bórralo allí a mano.
