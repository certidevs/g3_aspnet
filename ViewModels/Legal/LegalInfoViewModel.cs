namespace G3AspNet.ViewModels.Legal;

/// <summary>
/// Datos del titular que exigen el aviso legal (art. 10 LSSI-CE) y la política de privacidad (art. 13 RGPD).
/// Salen de la configuración (<c>Taller</c> e <c>Invoice</c>); lo que falte se muestra como pendiente.
/// </summary>
public sealed class LegalInfoViewModel
{
    public const string Pending = "pendiente de configurar";

    /// <summary>Nombre comercial con el que se conoce el taller.</summary>
    public required string TradeName { get; init; }

    public required string LegalName { get; init; }

    public required string TaxId { get; init; }

    public required string Address { get; init; }

    public required string Email { get; init; }

    public required string Phone { get; init; }

    /// <summary>Datos de inscripción en el Registro Mercantil.</summary>
    public required string Registry { get; init; }

    /// <summary>Fecha de la última revisión de los textos legales.</summary>
    public required DateOnly LastUpdated { get; init; }

    /// <summary>Fecha en español aunque el servidor tenga otra cultura, p. ej. «10 de diciembre de 2026».</summary>
    public string LastUpdatedText =>
        LastUpdated.ToString("d 'de' MMMM 'de' yyyy", System.Globalization.CultureInfo.GetCultureInfo("es-ES"));

    public bool HasEmail => Email != Pending;
}
