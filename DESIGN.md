---
system: TALLER .NET — Industrial Workshop Design System
version: 1.3.0
direction: Industrial Precision & High-Contrast Telemetry
wcag_target: AA
tokens:
  typography:
    families:
      display: '"Oswald", Impact, "Arial Narrow", sans-serif'
      body: '"Roboto", system-ui, -apple-system, "Segoe UI", Arial, sans-serif'
    body_scale:
      base: 1rem          # 16px — lectura principal, tablas y formularios
      compact: 0.95rem    # 15.2px — descripciones de tarjetas y pasos
      caption: 0.85rem    # 13.6px — metadatos, etiquetas y avisos secundarios
    headings:
      hero: "clamp(2.5rem, 2rem + 3vw, 4.25rem)"
      section: 1.75rem
      card: 1.15rem
  color:
    light:
      primary: "#dc2318"            # 4.9:1 sobre blanco (WCAG AA)
      primary-hover: "#b81d14"
      primary-active: "#7a1510"
      on-primary: "#ffffff"
      surface: "#ffffff"
      surface-container: "#f8f9fa"
      surface-inverse: "#151515"
      on-surface: "#212529"
      on-surface-variant: "#6c757d"
      on-surface-inverse: "#ffffff"
      link: "#a51c15"
      outline: "#dee2e6"
      outline-strong: "#151515"
    dark:
      primary: "#dc2318"
      primary-text-on-dark: "#ff7a72" # Coral compensado ≥ 4.5:1 sobre fondos oscuros
      on-primary: "#ffffff"
      surface: "#212529"
      surface-container: "#2b3035"
      surface-inverse: "#0e0e0e"
      on-surface: "#f1f1f1"
      on-surface-variant: "#adb5bd"
      link: "#ff7a72"
      outline: "#495057"
    status:
      pending: "#6c757d"
      in-progress: "#0a58ca"
      waiting-parts: "#ffc107"      # Texto #212529 para contraste AA
      completed: "#146c43"
      delivered: "#151515"
      low-stock-alert: "#b02a37"
  interaction:
    touch-target-min: 2.75rem       # 44x44 px mínimo en acciones táctiles y de tabla
    focus-ring: "0 0 0 0.25rem rgba(220, 35, 24, 0.25)"
    radius-sm: 0.25rem
    radius-md: 0.5rem
    radius-lg: 1rem
    card-accent-border: "5px solid var(--g3-red)"
---

# Sistema de diseño de TALLER .NET

Reglas visuales de la interfaz web y de la factura en PDF. Los valores exactos están en la cabecera de este archivo.

Documentos relacionados: [Controladores y vistas](docs/controladores-y-vistas.md) · [Pulido visual](docs/uiux.md).

## 1. Dirección visual

La interfaz se inspira en la señalética de un taller, las órdenes de trabajo y los cuadros de instrumentos: rojo, negro y blanco, alto contraste y sin adornos.

Se aplica en `wwwroot/css/site.css`, en los retoques de `wwwroot/css/uiux.css` y en la factura (`Services/Invoices/InvoicePdf.cs`).

1. **Tipografía: dos familias y tres tamaños de cuerpo.**
   - **Oswald** (condensada) se usa en titulares, matrículas destacadas, cabeceras de tabla y cifras.
   - **Roboto** se usa en formularios, tablas e importes, con tres tamaños de cuerpo: `1rem`, `0.95rem` y `0.85rem`.
2. **Color con significado.**
   - El rojo de marca (`#dc2318`) se reserva para la acción principal de cada pantalla, el borde izquierdo de las tarjetas y el foco de teclado. En modo oscuro, cuando es texto o enlace, pasa a `--g3-red-on-dark` (`#ff7a72`) para mantener un contraste de al menos 4,5:1.
   - Los cinco estados de una reparación (`Pendiente`, `En progreso`, `Esperando recambios`, `Lista para entregar/recoger` y `Entregada`) usan el mismo color en las etiquetas (`_StatusBadge`), las cajas de resumen del inicio (`Views/Home/_SmallBox`), la barra de progreso del cliente (`Views/Home/_RepairSteps`) y el gráfico (`dashboard.js`). La cifra de `_SmallBox` es un `<p class="h3">` y no un encabezado, para no romper el orden h1 → h2.
   - Las cajas con valor cero (`.tono-cero`) pierden el color, de modo que en el panel solo llaman la atención los indicadores que piden intervención.

## 2. Componentes

- **Cabeceras con regla (`.taller-rule` / `h1.h2::after`):** subrayado de `4px` en degradado de `--g3-red` a transparente. Se repite en la portada, las vistas interiores y la factura.
- **Placas de matrícula (`.placa`):** tipografía monoespaciada, borde nítido y `white-space: nowrap` para que la matrícula no se parta.
- **Acciones del panel del mecánico (`.acciones-fila`):** los botones `Empezar`, `Terminar`, `Apuntar horas`, `Esperando recambios` y el acceso al detalle quedan en una sola fila (`flex-wrap: nowrap`) en escritorio y tableta, con un mínimo de `44 × 44 px` (`2.75rem`). Por debajo de `768px` la tabla pasa a tarjetas apiladas (`.tabla-tarjetas`) y conserva los roles ARIA (`table`, `row`, `cell`).
- **Importes:** el coste total de la ficha indica `(sin IVA)`. La factura PDF desglosa la base imponible y el IVA.

## 3. Accesibilidad (WCAG AA)

La interfaz sigue el nivel AA de las Pautas de Accesibilidad para el Contenido Web (WCAG).

- **Contraste:** `#dc2318` sobre `#ffffff` da 4,9:1. Las esperas de recambio usan `#ffc107` con texto `#212529`, y hay variantes propias en `[data-bs-theme="dark"]`.
- **Objetivos táctiles de 44 px:** `.dash-icon-btn`, `.theme-toggle`, `.btn-toggle-password`, `.acciones-fila .btn`, los campos de formulario y los enlaces del pie y del menú móvil tienen un mínimo de `2.75rem`.
- **Página actual sin depender del color (WCAG 1.4.1):** los enlaces de la barra, el pie y los desplegables llevan `aria-current="page"`. Se marcan con un subrayado rojo de `3px` (al menos 3:1 sobre la barra) y, en los desplegables, con fondo de marca y filete interior. En `forced-colors` el indicador usa `Highlight`.
- **Avisos:** el éxito es verde, con icono y `role="status"`; el error lleva icono y `role="alert"`; los avisos informativos y los estados vacíos son neutros, con acento rojo lateral, para que no parezcan errores.
- **Botones con contorno:** `btn-outline-secondary` (`#495057`) y `btn-outline-danger` (`#b02a37`) superan 4,5:1 también sobre pies grises y filas de stock bajo.
- **Auditoría:** axe-core (WCAG 2.2 AA y buenas prácticas) sin infracciones en 28 pantallas, en tema claro y oscuro.
- **Cabecera fija translúcida:** `position: sticky` con `backdrop-filter`. Es opaca si el navegador no lo admite o con `prefers-reduced-transparency`. `scroll-padding-block-start` evita que tape el foco o el destino de un ancla (WCAG 2.4.11).
- **Preferencias del sistema:** `prefers-contrast: more` refuerza bordes y grises; los desplazamientos al pasar el ratón solo se aplican con `prefers-reduced-motion: no-preference`.
- **Teclado y lectores de pantalla:**
  - Enlace para saltar al contenido (`skip-link` hacia `<main id="contenido-principal">`). Tiene su propia regla de ocultación, porque `.visually-hidden` de Bootstrap lleva `!important` y lo dejaba invisible incluso con el foco.
  - Foco visible propio (`:focus-visible`, con alternativa en `forced-colors`).
  - `aria-label` con la matrícula o la reparación en los listados repetitivos, e iconos decorativos con `aria-hidden="true"`.

## 4. Funciones modernas de la plataforma web

- **Esquema de color nativo (`color-scheme: light dark`):** sincronizado con `<meta name="color-scheme">`, `accent-color` de marca y `scrollbar-color` con contraste de al menos 3:1 (se mantiene `scrollbar-width: auto` por accesibilidad motora). Si el usuario vuelve al tema del sistema, se borra el ajuste de `localStorage` y la página vuelve a seguir al sistema.
- **Diálogos modales (`<dialog>`):** las confirmaciones de borrado o de cambio de estado sustituyen a `confirm()` por un `<dialog id="confirmDialog" closedby="closerequest">` nativo con `overscroll-behavior: contain` (en el modal y en `::backdrop`), foco inicial en **Cancelar** y animación de entrada y salida con `@starting-style` y `transition-behavior: allow-discrete`.
- **Transiciones entre páginas (`@view-transition`):** `navigation: auto` dentro de `@media (prefers-reduced-motion: no-preference)`.
- **Formularios:**
  - `field-sizing: content` vertical (`3lh`–`12lh`) en las descripciones.
  - Validación visual tras la interacción con `:user-invalid` y `:has()`, sincronizada con `aria-invalid`.
  - Atributos `inputmode`, `enterkeyhint` y `spellcheck="false"`.
  - Requisitos de contraseña encima de los campos, para que el teclado del móvil no los tape.
- **Copiar al portapapeles (Invoker Commands y Clipboard API):** botones `command="--copy"` con una región `role="status"` que aparece con `opacity`, en la configuración de la 2FA.
- **Tablas y Core Web Vitals:**
  - Regiones desplazables con `tabindex="0" role="region"`, cabeceras `sticky` y sombras laterales de desplazamiento en CSS puro (`local`/`scroll`).
  - `fetchpriority="high"` en la imagen principal de la portada.
  - `content-visibility: auto` con `contain-intrinsic-size` en los bloques que quedan fuera de la primera pantalla.
