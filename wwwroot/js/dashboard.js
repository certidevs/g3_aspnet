// Gráfico del inicio de administración. Los datos y los colores salen de la leyenda que
// pinta el servidor, así coinciden con las etiquetas de estado de toda la aplicación.
(() => {
    const canvas = document.querySelector("[data-status-chart]");
    if (!canvas || !window.Chart) {
        return;
    }

    const items = [...canvas.closest(".card-body").querySelectorAll("[data-status]")];

    const colors = () => {
        const surface = getComputedStyle(canvas.closest(".card")).backgroundColor;
        const swatches = items.map((item) => getComputedStyle(item.firstElementChild));
        return {
            background: swatches.map((style) => style.backgroundColor),
            // «Entregada» es casi negra: su borde claro la separa del fondo oscuro.
            border: swatches.map((style) => parseFloat(style.borderTopWidth) > 0 ? style.borderTopColor : surface)
        };
    };

    const initial = colors();
    const chart = new window.Chart(canvas, {
        type: "doughnut",
        data: {
            labels: items.map((item) => item.dataset.label),
            datasets: [{
                data: items.map((item) => Number(item.dataset.count)),
                backgroundColor: initial.background,
                borderColor: initial.border,
                borderWidth: 2
            }]
        },
        options: {
            maintainAspectRatio: false,
            cutout: "62%",
            animation: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? false : undefined,
            plugins: { legend: { display: false } }
        }
    });

    document.addEventListener("g3:theme", () => {
        const next = colors();
        chart.data.datasets[0].backgroundColor = next.background;
        chart.data.datasets[0].borderColor = next.border;
        chart.update();
    });
})();
