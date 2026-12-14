# Presentación del proyecto (Fundación Adecco y empresas)

Material orientado a sesiones con **consultores de empleabilidad**, **empresas colaboradoras** y **público no técnico**. El detalle técnico y de producto sigue en la [guía funcional](guia-funcional.md), el [README](../README.md) y la [demostración](demo.md).

Documentos del paquete:

| Documento | Uso |
|---|---|
| [Recorrido breve](demo.md#recorrido-de-3-minutos-y-30-segundos) | Demo de 3:30 con mecánico y cliente |
| Este dossier | Lectura previa y referencia durante la reunión |
| [Guion 45 minutos](guion-presentacion-adecco.md) | Cronometraje y plan B |
| [Esquema de diapositivas](diapositivas-presentacion-adecco.md) | Títulos, puntos y notas del orador |
| [Diapositivas (Marp)](diapositivas-presentacion-adecco.marp.md) | Exportar a PDF o PPTX |

## Resumen ejecutivo

**TALLER .NET** es una aplicación web que centraliza la operativa de un **taller mecánico**: clientes y vehículos, reparaciones con seguimiento de estado, almacén de recambios y un **área privada** para que cada cliente consulte sus vehículos y reparaciones.

Es un **proyecto académico del Grupo 3** (formación .NET), con alcance de **prototipo funcional avanzado**: reglas de negocio reales (stock, costes, historial) y tecnologías actuales del mercado laboral (.NET 10, ASP.NET Core MVC, Entity Framework Core, Identity).

**Beneficiarios del producto (visión negocio):**

- El **taller**: menos fricción entre recepción, mecánico y almacén; trazabilidad de piezas y costes.
- El **cliente**: transparencia sobre el estado de la reparación, piezas y coste total calculado.
- El **administrador**: gestión de cuentas y roles en un único sistema.

Repositorio público: [certidevs/g3_aspnet](https://github.com/certidevs/g3_aspnet).

## Contexto sectorial

Las pymes de automoción suelen combinar agenda, partes en papel o herramientas dispersas y poca visibilidad para el cliente final. La digitalización aporta:

- **Trazabilidad**: qué se hizo en cada vehículo, quién lo atendió y con qué piezas.
- **Stock fiable**: salidas automáticas al consumir recambios en una reparación.
- **Experiencia del cliente**: acceso autenticado a *sus* vehículos y reparaciones, sin ver datos de otros clientes.
- **Base para empleabilidad**: el proyecto demuestra la construcción completa de un producto web con roles, persistencia y pruebas.

TALLER .NET no sustituye un ERP completo; **demuestra un núcleo digital** que un taller podría ampliar en un piloto.

## Propuesta de valor (cuatro pilares)

| Pilar | Qué ofrece la aplicación |
|---|---|
| **Gestión integral del taller** | Vehículos, reparaciones, mecánico asignado, estados y tipos de intervención |
| **Almacén conectado al trabajo** | Catálogo de recambios; las piezas usadas en reparación ajustan el stock |
| **Cliente informado** | Perfil `Customer`: solo sus vehículos y reparaciones; ve coste total y piezas |
| **Seguridad y cuentas** | Registro, roles (`Admin`, `Mechanic`, `Customer`, `User`), permisos por recurso, doble factor, bloqueo tras intentos fallidos |

Detalle de permisos y reglas: [guía funcional](guia-funcional.md).

## Usuarios y recorridos

| Perfil | En la práctica |
|---|---|
| `Admin` | Usuarios del sistema y operación completa del taller |
| `Mechanic` | Vehículos y recambios; reparaciones y piezas que tiene asignadas |
| `Customer` | Consulta de sus vehículos, seguimiento de reparaciones y descarga de facturas |
| `User` | Cuenta recién registrada hasta que un administrador asigne otro rol |

```mermaid
flowchart TB
  subgraph taller [Operativa del taller]
    M[Mechanic] --> V[Vehículos]
    M --> R[Reparaciones]
    M --> P[Piezas en reparación]
    M --> S[Recambios y stock]
  end
  subgraph cliente [Experiencia cliente]
    C[Customer] --> V2[Sus vehículos]
    C --> R2[Sus reparaciones]
  end
  subgraph admin [Gestión]
    A[Admin] --> U[Administración de usuarios]
    A --> taller
  end
```

## Demostración recomendada en reunión

Guion y nombres de las cuentas de ejemplo: [demostración](demo.md) (solo entorno de desarrollo).

**Cinco escenarios que mejor transmiten valor:**

1. **Vista cliente** — `customer` ve solo sus matrículas; detalle de reparación con coste y piezas.
2. **Flujo mecánico** — alta de reparación, consumo de recambio y bajada de stock.
3. **Stock insuficiente** — la aplicación avisa y no guarda la línea.
4. **Precio histórico** — el precio de la línea en una reparación antigua no cambia si se actualiza el catálogo.
5. **Administración** — búsqueda de usuarios y cambio de rol de `User` a `Customer`.

Duración sugerida en vivo: unos **20 minutos**, dentro de una sesión de **45 minutos** ([guion](guion-presentacion-adecco.md)).

## Competencias y empleabilidad

El proyecto consolida habilidades demandadas en desarrollo web y en equipos ágiles:

| Competencia | Evidencia en el proyecto |
|---|---|
| Desarrollo back-end .NET | ASP.NET Core MVC, .NET 10 |
| Modelo de datos y ORM | Entity Framework Core con SQLite y PostgreSQL |
| Autenticación y autorización | ASP.NET Core Identity, 2FA, políticas por rol y por recurso |
| Front-end web | Razor, Bootstrap 5 y AdminLTE, accesibilidad WCAG 2.2 AA, tema claro/oscuro |
| Calidad | Pruebas unitarias y de integración (xUnit) en `tests/G3AspNet.Tests/` |
| Entrega e ingeniería | Docker, GitHub Actions (CI), Cloud Run con Cloud SQL, flujo de ramas y pull requests |
| Trabajo en equipo | Repositorio compartido, documentación y wiki sincronizada |

Formación contextualizada en un **dominio de negocio** (taller) facilita explicar el valor en entrevistas y en empresas del sector servicios y automoción.

## Evidencias de calidad

- Integración continua en cada cambio a `main` (insignia de CI en el [README](../README.md)).
- Conjunto de pruebas automatizadas (dominio, flujos del taller, cuentas y seguridad).
- Documentación estructurada: funcional, modelo de datos, demo y guías de contribución.
- Contenedor Docker para ejecutar la aplicación sin instalar el SDK en el auditorio.

## Madurez actual

| Aspecto | Estado |
|---|---|
| Funcionalidad de taller | Implementada: vehículos, flujo de reparaciones, stock, costes, área cliente |
| Seguridad | Permisos por rol y por recurso, 2FA, bloqueo y límite de peticiones |
| Entorno | Prototipo **en desarrollo**; adecuado para demo y evaluación formativa |
| Base de datos | SQLite local y migraciones de EF Core al arrancar con PostgreSQL |
| Despliegue | Perfil local, imagen Docker y flujo de despliegue a Cloud Run |

Mensaje para consultores: el equipo demuestra **capacidad de llevar un producto de cero a demo estable**; el paso a piloto con un taller requiere ensayar restauraciones, verificar la configuración y acordar el tratamiento de datos (véase la hoja de ruta).

## Hoja de ruta hacia un piloto

Hitos realistas alineados con el estado del código y la documentación técnica:

1. **Copias de seguridad** — ensayar la restauración de una copia de Cloud SQL y comprobar los datos.
2. **Cita y presupuesto** — el cliente pide cita y aprueba el presupuesto antes de empezar (propuesta de la [planificación](planning.md)).
3. **Reposición de stock** — registrar las entradas de almacén y su coste; el botón **Reponer** y el aviso de stock bajo ya existen.
4. **Licencia y gobernanza** — declarar la licencia del repositorio y acordar los criterios de uso con la empresa colaboradora.
5. **Piloto controlado** — despliegue en un entorno de prueba con un taller y opiniones de usuarios reales.

## Preguntas frecuentes (consultores y empresas)

### ¿Se puede usar en producción hoy?

No como producto terminado. Es un **prototipo formativo**. El repositorio incluye migraciones PostgreSQL y un despliegue en Cloud Run. La hoja de ruta describe el camino hacia un piloto.

### ¿Qué datos personales maneja?

Cuentas de usuario (correo, nombre visible, avatar opcional), vehículos asociados al propietario y reparaciones. Usa el modelo estándar de Identity. En un piloto habría que aplicar política de privacidad, retención y hosting conforme a RGPD.

### ¿Cuánto cuesta desplegarlo?

Tecnologías abiertas: puede ejecutarse en un servidor modesto o contenedor; SQLite es suficiente para demo; el despliegue configurado utiliza PostgreSQL en Cloud SQL. Sin licencias de producto propietario obligatorias para la demo actual.

### ¿Qué necesitaríamos de una empresa colaboradora?

Acceso a 2–3 usuarios de prueba (recepción, mecánico, cliente), validación de flujos reales y comentarios en 4–6 semanas; no requiere integración con su ERP en una primera fase.

### ¿Cómo se evalúa al equipo en una sesión?

Demo en vivo, explicación de roles y reglas de negocio, y conversación sobre las tecnologías y el trabajo con Git. Material de apoyo: [esquema de diapositivas](diapositivas-presentacion-adecco.md).

## Anexos

| Recurso | Enlace |
|---|---|
| Guía funcional | [guia-funcional.md](guia-funcional.md) |
| Modelo de datos (Mermaid) | [diagrama-er.md](diagrama-er.md) |
| Diagrama ER (imagen) | [img/modelo_entidad_relacion.png](img/modelo_entidad_relacion.png) |
| Instalación y ejecución | [README](../README.md#ejecutar-en-local) |
| Equipo Grupo 3 | [README](../README.md#equipo) |
