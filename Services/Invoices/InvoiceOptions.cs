namespace G3AspNet.Services.Invoices;

/// <summary>Datos del taller que emite las facturas. Se leen de la sección <c>Invoice</c>.</summary>
public sealed class InvoiceOptions
{
    /// <summary>Porcentaje de IVA que se suma a los precios de la aplicación.</summary>
    public decimal VatRate { get; set; } = 21m;

    public string IssuerName { get; set; } = "TALLER .NET";

    public string IssuerTaxId { get; set; } = string.Empty;

    public string IssuerAddress { get; set; } = string.Empty;

    public string IssuerPhone { get; set; } = string.Empty;

    public string IssuerEmail { get; set; } = string.Empty;

    /// <summary>Datos de inscripción en el Registro Mercantil, si el taller es una sociedad.</summary>
    public string IssuerRegistry { get; set; } = string.Empty;

    public string PaymentMethod { get; set; } = "Transferencia bancaria";

    /// <summary>IBAN al que se paga; si está vacío no se imprime.</summary>
    public string Iban { get; set; } = string.Empty;

    /// <summary>Días desde la emisión hasta el vencimiento. Con 0 el pago es a la entrega.</summary>
    public int PaymentTermsDays { get; set; }

    /// <summary>Texto legal del pie (garantía, protección de datos...). Vacío para omitirlo.</summary>
    public string FooterNote { get; set; } =
        "Reparaciones con 12 meses o 20.000 km de garantía sobre mano de obra y piezas, salvo mal uso. " +
        "Los datos personales se tratan para la gestión de esta factura conforme al RGPD.";
}
