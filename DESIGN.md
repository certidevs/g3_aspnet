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

# Sistema de Diseño · TALLER .NET

## 1. Dirección visual y racionalidad

**TALLER .NET** adopta una dirección **Industrial de Precisión Automotriz** inspirada en la señalética de taller, las órdenes de trabajo técnicas y los cuadros de telemetría mecánicos, huyendo de plantillas genéricas de IA (sin fondos crema/beige, sin sombras difusas decorativas ni paletas pastel arbitrarias).

Los pilares que sostienen toda la interfaz web (`wwwroot/css/site.css`) y su gemelo impreso en PDF (`Services/Invoices/InvoicePdf.cs`) son:

1. **Jerarquía tipográfica estricta (2 familias, 3 tamaños de cuerpo):**
   - **Oswald** aporta verticalidad condensada y carácter industrial en titulares, matrículas destacadas, cabeceras de tabla y contadores numéricos.
   - **Roboto** garantiza legibilidad limpia en formularios densos, tablas operativas e importes económicos, limitada a tres escalas de cuerpo (`1rem`, `0.95rem` y `0.85rem`).
2. **Semántica cromática operativa:**
   - El rojo corporativo (`primary: #dc2318`) se reserva para la acción principal de cada pantalla, el acento estructural izquierdo de tarjetas y el foco de teclado. En modo oscuro, cuando actúa como texto o enlace, muta a `--g3-red-on-dark` (`#ff7a72`) para mantener contraste WCAG AA (≥ 4,5:1).
   - Los cinco estados del flujo de reparación (`Pendiente`, `En progreso`, `Esperando recambios`, `Lista para entregar/recoger` y `Entregada`) mantienen exactamente el mismo código de color en insignias (`_StatusBadge`), cajas de resumen (`_SmallBox`, cuya cifra es un `<p class="h3">` y no un encabezado, para no romper el orden h1 → h2), barras de progreso del cliente (`_RepairSteps`) y gráficos (`dashboard.js`).
   - Las cajas informativas a cero (`.tono-cero`) pierden el color saturado para que en el panel solo reclamen atención los indicadores que exigen intervención.

## 2. Componentes clave y patrones responsivos

- **Cabeceras con regla desvanecida (`.taller-rule` / `h1.h2::after`):** Subrayado lineal de `4px` en gradiente de `--g3-red` a transparente que conecta visualmente portada, vistas interiores y facturas PDF.
- **Placas de matrícula (`.placa`):** Tipografía monoespaciada con borde nítido y `white-space: nowrap`, evitando cortes de matrícula en cualquier resolución.
- **Acciones en línea del panel del mecánico (`.acciones-fila`):** Los botones de transición rápida (`Empezar`, `Terminar`, `Apuntar horas`, `Esperando recambios` y acceso al detalle) se mantienen alineados en una única fila horizontal (`flex-wrap: nowrap`) en escritorio y tableta para evitar saltos visuales entre filas, garantizando áreas mínimas de `44 × 44 px` (`2.75rem`). En pantallas móviles (`< 768px`), la tabla se transforma en tarjetas apiladas (`.tabla-tarjetas`) preservando los roles ARIA (`table`, `row`, `cell`) para lectores de pantalla.
- **Transparencia económica:** Los importes de reparación en ficha muestran explícitamente la indicación `(sin IVA)` junto al coste total antes de emitir la factura PDF donde se desglosa base imponible + IVA.

## 3. Criterios de accesibilidad (WCAG AA)

- **Contraste verificado:** `#dc2318` sobre `#ffffff` (4,9:1), `#ffc107` con texto oscuro `#212529` en esperas de recambio y variantes adaptadas bajo `[data-bs-theme="dark"]`.
- **Targets táctiles ≥ 44 px:** `.dash-icon-btn`, `.theme-toggle`, `.btn-toggle-password` y `.acciones-fila .btn` respetan un mínimo de `2.75rem`.
- **Página actual sin depender del color (WCAG 1.4.1):** los enlaces de la barra, el pie y los desplegables llevan `aria-current="page"`; visualmente, subrayado rojo de `3px` (≥ 3:1 sobre la barra) y, en desplegables, fondo de marca con filete interior. En `forced-colors` el indicador pasa a `Highlight`.
- **Avisos con significado claro:** éxito en verde con icono y `role="status"`; error con icono y `role="alert"`; los avisos informativos y estados vacíos son neutros con acento rojo lateral (antes eran rojos o rosas y parecían errores).
- **Contraste de botones contorneados:** `btn-outline-secondary` (`#495057`) y `btn-outline-danger` (`#b02a37`) superan 4,5:1 también sobre pies grises y filas de stock bajo. Auditoría axe-core (WCAG 2.2 AA + buenas prácticas) sin infracciones en 28 pantallas, tema claro y oscuro.
- **Cabecera adherida translúcida:** `position: sticky` con `backdrop-filter`, opaca si el navegador no lo soporta o con `prefers-reduced-transparency`; `scroll-padding-block-start` evita que tape el foco o el destino de un ancla (WCAG 2.4.11).
- **Controles de 44 px:** campos de formulario, enlaces del pie y del menú móvil con `min-block-size: 2.75rem`.
- **Preferencias del sistema:** `prefers-contrast: more` refuerza bordes y grises; los desplazamientos al pasar el ratón solo se aplican con `prefers-reduced-motion: no-preference`.
- **Navegación por teclado y lectores de pantalla:** Enlace de salto al inicio (`skip-link` hacia `<main id="contenido-principal">`, con su propia regla de ocultación: la `.visually-hidden` de Bootstrap lleva `!important` y lo dejaba invisible incluso enfocado), foco visible personalizado (`:focus-visible` con respaldo `forced-colors`), etiquetas `aria-label` contextualizadas por matrícula/reparación en listados repetitivos e iconos decorativos marcados con `aria-hidden="true"`.

## 4. Patrones de Plataforma Web Moderna (Modern Web Guidance)

- **Esquema cromático nativo (`color-scheme: light dark`):** Sincronizado con `<meta name="color-scheme">`, `accent-color` corporativo y `scrollbar-color` con contraste ≥ 3:1 (conservando `scrollbar-width: auto` para accesibilidad motora). Si el usuario revierte al tema actual del sistema operativo, se elimina el ajuste manual en `localStorage` para volver a seguir al sistema automáticamente.
- **Diálogos modales en `top-layer` (`<dialog>`):** Las confirmaciones destructivas o de estado mejoran progresivamente los `confirm()` hacia un `<dialog id="confirmDialog" closedby="closerequest">` nativo con `overscroll-behavior: contain` (en modal y `::backdrop`), foco inicial en la acción segura (**Cancelar**) y animación de entrada/salida mediante `@starting-style` y `transition-behavior: allow-discrete`.
- **Transiciones MPA (`@view-transition`):** Activadas con `navigation: auto` bajo `@media (prefers-reduced-motion: no-preference)`.
- **Formularios modernos:** `field-sizing: content` vertical (`3lh`–`12lh`) en áreas de descripción, validación visual post-interacción con `:user-invalid` + `:has()` sincronizada con `aria-invalid`, atributos `inputmode` / `enterkeyhint` / `spellcheck="false"` y lista de requisitos de contraseña situada encima de los campos para evitar que el teclado virtual móvil la oculte.
- **Copiado declarativo (`Invoker Commands` + `Clipboard API`):** Botones `command="--copy"` con región viva `role="status"` mostrada por `opacity` en la configuración TOTP 2FA.
- **Tablas y Core Web Vitals:** Regiones desplazables con `tabindex="0" role="region"`, cabeceras `sticky`, sombras laterales de desplazamiento en CSS puro (`local`/`scroll`), `fetchpriority="high"` en el recurso LCP de portada y `content-visibility: auto` con `contain-intrinsic-size` en bloques situados bajo el pliegue inicial.
