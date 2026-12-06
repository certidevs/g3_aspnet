(() => {
    const toggle = document.querySelector("[data-theme-toggle]");
    const metaScheme = document.querySelector('meta[name="color-scheme"]');
    const mediaQuery = window.matchMedia("(prefers-color-scheme: dark)");

    const getStoredTheme = () => {
        try {
            const value = localStorage.getItem("g3-theme");
            return value === "dark" || value === "light" ? value : null;
        } catch {
            return null;
        }
    };

    const updateLabel = () => {
        if (!toggle) return;
        const isDark = document.documentElement.getAttribute("data-bs-theme") === "dark";
        const label = isDark ? "Cambiar a tema claro" : "Cambiar a tema oscuro";
        const icon = toggle.querySelector("[data-theme-icon]");
        if (icon) {
            icon.classList.toggle("fa-sun", isDark);
            icon.classList.toggle("fa-moon", !isDark);
        }
        toggle.setAttribute("aria-label", label);
        toggle.setAttribute("title", label);
    };

    const applyTheme = (storedOverride) => {
        const resolved = storedOverride ?? (mediaQuery.matches ? "dark" : "light");
        document.documentElement.setAttribute("data-bs-theme", resolved);
        if (metaScheme) {
            metaScheme.content = storedOverride ?? "light dark";
        }
        document.dispatchEvent(new CustomEvent("g3:theme", { detail: resolved }));
        updateLabel();
    };

    if (toggle) {
        toggle.addEventListener("click", () => {
            const currentRendered = document.documentElement.getAttribute("data-bs-theme") === "dark" ? "dark" : "light";
            const nextTheme = currentRendered === "dark" ? "light" : "dark";
            const systemTheme = mediaQuery.matches ? "dark" : "light";

            // Si coincide con la preferencia del sistema, se elimina el ajuste manual para seguir al SO.
            try {
                if (nextTheme === systemTheme) {
                    localStorage.removeItem("g3-theme");
                } else {
                    localStorage.setItem("g3-theme", nextTheme);
                }
            } catch {}

            applyTheme(nextTheme === systemTheme ? null : nextTheme);
        });
    }

    mediaQuery.addEventListener("change", () => {
        if (!getStoredTheme()) {
            applyTheme(null);
        }
    });

    window.addEventListener("storage", (event) => {
        if (event.key === "g3-theme") {
            applyTheme(getStoredTheme());
        }
    });

    updateLabel();
})();

// Filas clicables: es un atajo para el ratón. Con teclado se usa el enlace o botón de la fila.
document.addEventListener("click", (event) => {
    const row = event.target.closest("tr[data-href]");
    if (!row || event.target.closest("a, button, input, select, textarea, label, form")) {
        return;
    }
    if (window.getSelection()?.toString()) {
        return;
    }
    window.location.assign(row.dataset.href);
});

// Mejora progresiva de confirmaciones bloqueantes (window.confirm) hacia <dialog> nativo accesible.
(() => {
    const dialog = document.getElementById("confirmDialog");
    const messageEl = document.getElementById("confirmDialogMessage");
    if (!dialog || !messageEl || typeof dialog.showModal !== "function") {
        return;
    }

    const confirmedForms = new WeakSet();
    let pendingSubmission = null;
    let supportsDisplayTransition;

    const canTransitionDisplay = () => {
        if (supportsDisplayTransition !== undefined) return supportsDisplayTransition;
        if (!window.CSS?.supports?.("transition-behavior", "allow-discrete") || !document.body) {
            supportsDisplayTransition = false;
            return false;
        }
        const probe = document.createElement("div");
        probe.style.cssText = "transition: display 1s allow-discrete !important; display: block;";
        document.body.appendChild(probe);
        getComputedStyle(probe).display;
        probe.style.display = "none";
        supportsDisplayTransition = getComputedStyle(probe).display === "block";
        probe.remove();
        return supportsDisplayTransition;
    };

    const supportsTopLayerExit = () =>
        Boolean(window.CSS?.supports?.("overlay", "auto")) && canTransitionDisplay();

    const closeTopLayer = async (returnValue = "") => {
        if (!dialog.open) return;
        if (!supportsTopLayerExit()) {
            dialog.setAttribute("data-closing", "");
            const animations = dialog.getAnimations({ subtree: true });
            if (animations.length > 0) {
                await Promise.race([
                    Promise.allSettled(animations.map((animation) => animation.finished)),
                    new Promise((resolve) => setTimeout(resolve, 400))
                ]);
            }
            if (!dialog.hasAttribute("data-closing")) return;
            dialog.removeAttribute("data-closing");
        }
        dialog.close(returnValue);
    };

    const extractConfirmMessage = (form) => {
        if (form.dataset.confirm) {
            return form.dataset.confirm;
        }
        const inlineAttr = form.getAttribute("onsubmit") || "";
        const literalMatch = inlineAttr.match(/confirm\(\s*(['"])(.*?)\1\s*\)/);
        return literalMatch ? literalMatch[2] : null;
    };

    dialog.addEventListener("cancel", (event) => {
        event.preventDefault();
        closeTopLayer("");
    });

    dialog.querySelector("form[method='dialog']")?.addEventListener("submit", (event) => {
        if (!supportsTopLayerExit()) {
            event.preventDefault();
            const value = event.submitter?.value || "";
            closeTopLayer(value);
        }
    });

    dialog.addEventListener("close", () => {
        const choice = dialog.returnValue;
        dialog.returnValue = "";
        const pending = pendingSubmission;
        pendingSubmission = null;

        if (choice !== "confirm" || !pending) {
            return;
        }

        const { form, submitter } = pending;
        confirmedForms.add(form);
        const previousOnsubmit = form.onsubmit;
        form.onsubmit = null;
        try {
            if (submitter && submitter.isConnected) {
                form.requestSubmit(submitter);
            } else {
                form.requestSubmit();
            }
        } finally {
            form.onsubmit = previousOnsubmit;
        }
    });

    document.addEventListener("submit", (event) => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || confirmedForms.has(form)) {
            confirmedForms.delete(form);
            return;
        }

        const message = extractConfirmMessage(form);
        if (!message) {
            return;
        }

        event.preventDefault();
        event.stopImmediatePropagation();
        pendingSubmission = { form, submitter: event.submitter };
        messageEl.textContent = message;

        const confirmBtn = dialog.querySelector("[data-dialog-confirm]");
        if (confirmBtn) {
            const isDanger = event.submitter?.classList.contains("btn-outline-danger")
                || event.submitter?.classList.contains("btn-danger")
                || /eliminar|quitar|desactivar/i.test(message);
            confirmBtn.classList.toggle("btn-danger", isDanger);
            confirmBtn.classList.toggle("btn-primary", !isDanger);
        }

        dialog.showModal();
    }, true);
})();

// Botones declarativos de copiado (Invoker Commands command="--copy" + fallback click).
(() => {
    const timers = new WeakMap();
    let lastAnnouncement = "";

    const legacyCopy = (text) => {
        const previousFocus = document.activeElement;
        const field = Object.assign(document.createElement("textarea"), { value: text });
        field.setAttribute("readonly", "");
        field.style.cssText = "position:fixed;inset-block-start:0;opacity:0";
        document.body.append(field);
        field.select();
        try {
            return document.execCommand("copy");
        } finally {
            field.remove();
            previousFocus?.focus?.({ preventScroll: true });
        }
    };

    const report = (button, ok) => {
        const tip = button.nextElementSibling?.matches?.('[role="status"]') ? button.nextElementSibling : null;
        const icon = button.querySelector("[data-copy-icon]");
        clearTimeout(timers.get(button));
        button.removeAttribute("data-copied");
        button.removeAttribute("data-failed");

        if (icon) {
            icon.classList.toggle("fa-check", ok);
            icon.classList.toggle("fa-copy", !ok);
        }

        let message = ok ? "Copiado" : "Error al copiar";
        if (message === lastAnnouncement) {
            message += "\u00A0";
        }
        lastAnnouncement = message;

        if (tip) {
            tip.textContent = "";
            void button.offsetWidth;
            requestAnimationFrame(() => { tip.textContent = message; });
        }

        button.setAttribute(ok ? "data-copied" : "data-failed", "");
        timers.set(button, setTimeout(() => {
            button.removeAttribute("data-copied");
            button.removeAttribute("data-failed");
            if (icon) {
                icon.classList.remove("fa-check");
                icon.classList.add("fa-copy");
            }
            if (tip) {
                tip.textContent = "";
            }
        }, 2000));
    };

    const copyFromTarget = async (button, target) => {
        const text = target.matches("input, textarea") ? target.value.trim() : target.innerText.trim();
        if (!text) return;
        try {
            if (!navigator.clipboard?.writeText) {
                throw new Error("Clipboard unavailable");
            }
            await navigator.clipboard.writeText(text);
            report(button, true);
        } catch {
            report(button, legacyCopy(text));
        }
    };

    if ("CommandEvent" in window) {
        document.addEventListener("command", (event) => {
            if (event.command === "--copy" && event.source && event.target) {
                copyFromTarget(event.source, event.target);
            }
        }, true);
    } else {
        document.addEventListener("click", (event) => {
            if (event.defaultPrevented) return;
            const button = event.target.closest('button[command="--copy"]');
            if (!button) return;
            const targetId = button.getAttribute("commandfor");
            const target = targetId ? document.getElementById(targetId) : null;
            if (target) {
                copyFromTarget(button, target);
            }
        });
    }
})();

// Los globos de validación propios del navegador salen en su idioma: se sustituye el texto
// para que estén en español en cualquier equipo, y se sincroniza aria-invalid con :user-invalid.
(() => {
    const translated = new WeakSet();
    const ariaFlagged = new WeakSet();
    const supportsUserInvalid = Boolean(window.CSS?.supports?.("selector(:user-invalid)"));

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

    const syncAria = (field) => {
        if (!supportsUserInvalid || !field?.matches?.("input, select, textarea")) {
            return;
        }
        if (field.classList.contains("input-validation-error")) {
            field.setAttribute("aria-invalid", "true");
            return;
        }
        if (field.matches(":user-invalid")) {
            field.setAttribute("aria-invalid", "true");
            ariaFlagged.add(field);
        } else if (ariaFlagged.has(field) || field.getAttribute("aria-invalid") !== "true") {
            field.setAttribute("aria-invalid", "false");
            ariaFlagged.delete(field);
        }
    };

    document.querySelectorAll("input, select, textarea").forEach(syncAria);

    // El evento "invalid" no se propaga: hay que escucharlo en la fase de captura.
    document.addEventListener("invalid", (event) => {
        const field = event.target;
        if (!field.validity?.customError) {
            const message = messageFor(field);
            if (message) {
                field.setCustomValidity(message);
                translated.add(field);
            }
        }
        syncAria(field);
    }, true);

    const resetAndSync = (event) => {
        if (translated.delete(event.target)) {
            event.target.setCustomValidity("");
        }
        syncAria(event.target);
    };

    document.addEventListener("input", resetAndSync, true);
    document.addEventListener("change", resetAndSync, true);
    document.addEventListener("blur", (event) => syncAria(event.target), true);
})();
