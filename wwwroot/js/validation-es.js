// Mensajes que jQuery Validation genera en el navegador cuando el servidor no envía uno propio,
// por ejemplo los de los atributos min, max, step o type="email" de un campo.
(($) => {
    const format = $.validator.format;

    $.extend($.validator.messages, {
        required: "Este campo es obligatorio.",
        remote: "Revisa este campo.",
        email: "Escribe un email válido.",
        url: "Escribe una dirección web válida.",
        date: "Escribe una fecha válida.",
        dateISO: "Escribe una fecha válida (AAAA-MM-DD).",
        number: "Escribe un número válido.",
        digits: "Escribe solo dígitos.",
        equalTo: "Los valores no coinciden.",
        maxlength: format("No escribas más de {0} caracteres."),
        minlength: format("Escribe al menos {0} caracteres."),
        rangelength: format("Escribe entre {0} y {1} caracteres."),
        range: format("Escribe un valor entre {0} y {1}."),
        max: format("Escribe un valor menor o igual que {0}."),
        min: format("Escribe un valor mayor o igual que {0}."),
        step: format("Escribe un múltiplo de {0}.")
    });
})(jQuery);
