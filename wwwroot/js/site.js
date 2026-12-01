(() => {
    const toggle = document.querySelector("[data-theme-toggle]");
    if (!toggle) {
        return;
    }

    // El icono y la etiqueta dicen a qué tema se cambiará.
    const updateLabel = () => {
        const isDark = document.documentElement.getAttribute("data-bs-theme") === "dark";
        const label = isDark ? "Cambiar a tema claro" : "Cambiar a tema oscuro";
        const icon = toggle.querySelector("[data-theme-icon]");
        icon.classList.toggle("fa-sun", isDark);
        icon.classList.toggle("fa-moon", !isDark);
        toggle.setAttribute("aria-label", label);
        toggle.setAttribute("title", label);
    };

    toggle.addEventListener("click", () => {
        const nextTheme = document.documentElement.getAttribute("data-bs-theme") === "dark"
            ? "light"
            : "dark";
        document.documentElement.setAttribute("data-bs-theme", nextTheme);
        localStorage.setItem("g3-theme", nextTheme);
        document.dispatchEvent(new CustomEvent("g3:theme", { detail: nextTheme }));
        updateLabel();
    });

    updateLabel();
})();

// Filas clicables: es un atajo para el ratón. Con teclado se usa el enlace o botón de la fila.
document.addEventListener("click", (event) => {
    const row = event.target.closest("tr[data-href]");
    if (!row || event.target.closest("a, button, input, select, textarea, label, form")) {
        return;
    }
    if (window.getSelection().toString()) {
        return;
    }
    window.location.assign(row.dataset.href);
});

// Los globos de validación propios del navegador salen en su idioma: se sustituye el texto
// para que estén en español en cualquier equipo. Afecta a los formularios sin jQuery Validation.
(() => {
    // Solo se limpia el mensaje puesto aquí, no el que haya puesto otro script.
    const translated = new WeakSet();

    const messageFor = (field) => {
        const { validity, type } = field;
        if (validity.valueMissing) {
            if (type === "checkbox") return "Marca esta casilla para continuar.";
            if (field.tagName === "SELECT" || type === "radio") return "Elige una opción.";
            return "Completa este campo.";
        }
        if (validity.badInput) return type === "number" ? "Escribe un número válido." : "Revisa este valor.";
        if (validity.typeMismatch) return type === "email" ? "Escribe un email válido." : "Revisa este valor.";
        if (validity.rangeUnderflow) return `Escribe un valor mayor o igual que ${field.min}.`;
        if (validity.rangeOverflow) return `Escribe un valor menor o igual que ${field.max}.`;
        if (validity.stepMismatch) return "El número tiene más decimales o un salto no permitido.";
        if (validity.tooShort) return `Escribe al menos ${field.minLength} caracteres.`;
        if (validity.tooLong) return `No escribas más de ${field.maxLength} caracteres.`;
        if (validity.patternMismatch) return "El formato no es válido.";
        return "";
    };

    // El evento "invalid" no se propaga: hay que escucharlo en la fase de captura.
    document.addEventListener("invalid", (event) => {
        const field = event.target;
        if (field.validity.customError) return;

        const message = messageFor(field);
        if (message) {
            field.setCustomValidity(message);
            translated.add(field);
        }
    }, true);

    // Un mensaje propio deja el campo como no válido: se quita en cuanto cambia el valor.
    const reset = (event) => {
        if (translated.delete(event.target)) {
            event.target.setCustomValidity("");
        }
    };
    document.addEventListener("input", reset, true);
    document.addEventListener("change", reset, true);
})();
