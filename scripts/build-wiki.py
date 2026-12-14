#!/usr/bin/env python3
"""Genera las páginas del wiki de GitHub a partir de la documentación del repositorio.

Uso: build-wiki.py <raiz_repo> <carpeta_salida>

Lo ejecuta el workflow .github/workflows/sync-wiki.yml.
Para publicar un documento nuevo, añádelo al diccionario PAGES.
"""
import os
import re
import sys

REPO_URL = "https://github.com/" + os.environ.get("GITHUB_REPOSITORY", "certidevs/g3_aspnet")
BRANCH = "main"

# fuente en el repositorio -> nombre de página del wiki
PAGES = {
    "README.md": "Home",
    "docs/primeros-pasos.md": "Primeros pasos",
    "docs/arquitectura.md": "Arquitectura",
    "docs/base-de-datos-y-migraciones.md": "Base de datos y migraciones",
    "docs/autenticacion-y-roles.md": "Autenticación y roles",
    "docs/controladores-y-vistas.md": "Controladores y vistas",
    "docs/configuracion.md": "Configuración",
    "docs/testing-y-ci.md": "Pruebas e integración continua",
    "docs/guia-produccion.md": "Guía de producción",
    "docs/despliegue.md": "Despliegue",
    "docs/guia-funcional.md": "Guía funcional",
    "docs/diagrama-er.md": "Modelo de datos",
    "docs/demo.md": "Demostración",
    "docs/observabilidad.md": "Observabilidad",
    "docs/problemas-frecuentes.md": "Problemas frecuentes",
    "docs/guias-por-rol/README.md": "Guías por rol",
    "docs/guias-por-rol/administrador.md": "Guía del administrador",
    "docs/guias-por-rol/mecanico.md": "Guía del mecánico",
    "docs/guias-por-rol/cliente.md": "Guía del cliente",
    "docs/guias-por-rol/usuario.md": "Guía del usuario",
    "docs/guia-pruebas-web.md": "Pruebas manuales",
    "CONTRIBUTING.md": "Guía de contribución",
    "docs/IDE-SETUP.md": "Guía de IDE",
    "docs/DEPENDENCIAS.md": "Dependencias",
    "docs/presentacion-adecco.md": "Presentación externa",
    "docs/guion-presentacion-adecco.md": "Guion presentación Adecco",
    "docs/diapositivas-presentacion-adecco.md": "Diapositivas presentación",
    "docs/diapositivas-presentacion-adecco.marp.md": "Diapositivas (Marp)",
    "docs/guion-9-diapositivas-adecco.md": "Guion de 9 diapositivas",
    "docs/planning.md": "Planificación",
    "docs/informe-identity-y-roles.md": "Informe de Identity (histórico)",
}

LINK = re.compile(r"(\]\()([^)\s]+)(\))")
# Imágenes en Markdown: ![texto](ruta). Se convierten antes que los enlaces.
IMAGE = re.compile(r"(!\[[^\]]*\]\()([^)\s]+)(\))")
# Rutas en atributos HTML, como el logo con <picture> del README.
HTML_ATTR = re.compile(r'(\b(?:src|srcset|href)=")([^"]+)(")')


def wiki_slug(name: str) -> str:
    return name.replace(" ", "-")


def convert_target(target: str, src: str, root: str, is_image: bool = False) -> str:
    if re.match(r"^(https?:|mailto:|#)", target):
        return target
    path, _, anchor = target.partition("#")
    resolved = os.path.normpath(os.path.join(os.path.dirname(src), path))
    suffix = f"#{anchor}" if anchor else ""
    if resolved in PAGES:
        return wiki_slug(PAGES[resolved]) + suffix
    kind = "tree" if os.path.isdir(os.path.join(root, resolved)) else "blob"
    raw = "?raw=true" if is_image and kind == "blob" else ""
    return f"{REPO_URL}/{kind}/{BRANCH}/{resolved}{raw}{suffix}"


def convert(text: str, src: str, root: str) -> str:
    out, in_code = [], False
    for line in text.splitlines():
        if line.lstrip().startswith("```"):
            in_code = not in_code
        if not in_code:
            line = IMAGE.sub(
                lambda m: m.group(1) + convert_target(m.group(2), src, root, is_image=True) + m.group(3),
                line,
            )
            line = LINK.sub(
                lambda m: m.group(1) + convert_target(m.group(2), src, root) + m.group(3),
                line,
            )
            line = HTML_ATTR.sub(
                lambda m: m.group(1)
                + convert_target(m.group(2), src, root, is_image=not m.group(1).startswith("href"))
                + m.group(3),
                line,
            )
        out.append(line)
    return "\n".join(out) + "\n"


def main() -> None:
    root, dest = sys.argv[1], sys.argv[2]
    os.makedirs(dest, exist_ok=True)
    for src, name in PAGES.items():
        with open(os.path.join(root, src), encoding="utf-8") as f:
            body = convert(f.read(), src, root)
        with open(os.path.join(dest, wiki_slug(name) + ".md"), "w", encoding="utf-8") as f:
            f.write(body)

    sidebar = ["**TALLER .NET**", "", "- [Inicio](Home)"]
    for src, name in PAGES.items():
        if name != "Home":
            sidebar.append(f"- [{name}]({wiki_slug(name)})")
    sidebar += ["", f"[Repositorio]({REPO_URL})"]
    with open(os.path.join(dest, "_Sidebar.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(sidebar) + "\n")

    footer = [
        "---",
        f"[🏠 Inicio](Home) · [📦 Repositorio]({REPO_URL}) · [🐛 Informar de error / Issue]({REPO_URL}/issues) · [📖 Guía de contribución](Guía-de-contribución)",
        "",
        f"> *Documentación sincronizada automáticamente desde el repositorio `{REPO_URL.replace('https://github.com/', '')}` (rama `{BRANCH}`). Los cambios deben editarse en los archivos fuente del repositorio.*"
    ]
    with open(os.path.join(dest, "_Footer.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(footer) + "\n")


if __name__ == "__main__":
    main()
