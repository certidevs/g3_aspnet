namespace G3AspNet.Services;

/// <summary>
/// Datos públicos del taller. Se leen de la sección <c>Taller</c>; lo que quede vacío no se muestra.
/// </summary>
public sealed class WorkshopOptions
{
    /// <summary>Nombre legal de la empresa que lleva el taller; se muestra en el pie de página.</summary>
    public string RazonSocial { get; set; } = "";

    /// <summary>Teléfono tal como se quiere leer, por ejemplo «+34 910 000 000».</summary>
    public string Telefono { get; set; } = "";

    /// <summary>Número de WhatsApp con prefijo internacional.</summary>
    public string WhatsApp { get; set; } = "";

    public string Direccion { get; set; } = "";

    /// <summary>Enlace al mapa. Si falta, se busca la dirección en Google Maps.</summary>
    public string MapaUrl { get; set; } = "";

    /// <summary>Filas del horario, en el orden en que se muestran.</summary>
    public List<ScheduleEntry> Horario { get; set; } = [];

    /// <summary>Días de cierre además de los del horario, con formato AAAA-MM-DD.</summary>
    public List<DateOnly> Festivos { get; set; } = [];

    public string? PhoneLink => Digits(Telefono) is { Length: > 0 } number
        ? $"tel:{(Telefono.TrimStart().StartsWith('+') ? "+" : "")}{number}"
        : null;

    public string? WhatsAppLink => Digits(WhatsApp) is { Length: > 0 } number ? $"https://wa.me/{number}" : null;

    public string? MapLink
    {
        get
        {
            if (Uri.TryCreate(MapaUrl, UriKind.Absolute, out var url) &&
                (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp))
            {
                return url.AbsoluteUri;
            }

            return string.IsNullOrWhiteSpace(Direccion)
                ? null
                : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(Direccion.Trim())}";
        }
    }

    private static string Digits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());
}

/// <summary>Una fila del horario. Sin horas de apertura y cierre, esos días está cerrado.</summary>
public sealed class ScheduleEntry
{
    public string Etiqueta { get; set; } = "";
    public List<DayOfWeek> Dias { get; set; } = [];

    // El horario no puede pasar de medianoche.
    public TimeOnly? Abre { get; set; }
    public TimeOnly? Cierra { get; set; }
}
