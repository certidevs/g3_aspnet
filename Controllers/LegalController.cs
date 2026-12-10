using G3AspNet.Services;
using G3AspNet.Services.Invoices;
using G3AspNet.ViewModels.Legal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace G3AspNet.Controllers;

/// <summary>Textos legales públicos: aviso legal, política de privacidad y política de cookies.</summary>
[AllowAnonymous]
[Route("legal")]
public sealed class LegalController(IOptionsSnapshot<WorkshopOptions> workshop, IOptionsSnapshot<InvoiceOptions> invoice) : Controller
{
    /// <summary>Fecha de la última revisión de los textos. Cámbiala cada vez que se modifiquen.</summary>
    private static readonly DateOnly LastUpdated = new(2026, 12, 10);

    [HttpGet("aviso-legal")]
    public IActionResult AvisoLegal() => View(BuildInfo());

    [HttpGet("privacidad")]
    public IActionResult Privacidad() => View(BuildInfo());

    [HttpGet("cookies")]
    public IActionResult Cookies() => View(BuildInfo());

    private LegalInfoViewModel BuildInfo()
    {
        var taller = workshop.Value;
        var issuer = invoice.Value;

        return new LegalInfoViewModel
        {
            TradeName = OrPending(issuer.IssuerName),
            LegalName = OrPending(taller.RazonSocial),
            TaxId = OrPending(issuer.IssuerTaxId),
            Address = OrPending(issuer.IssuerAddress, taller.Direccion),
            Email = OrPending(issuer.IssuerEmail),
            Phone = OrPending(issuer.IssuerPhone, taller.Telefono),
            Registry = OrPending(issuer.IssuerRegistry),
            LastUpdated = LastUpdated
        };
    }

    private static string OrPending(params string?[] candidates) =>
        candidates.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? LegalInfoViewModel.Pending;
}
