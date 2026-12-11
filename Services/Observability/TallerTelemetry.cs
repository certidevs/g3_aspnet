using System.Diagnostics;
using System.Diagnostics.Metrics;
using G3AspNet.Models.Enum;

namespace G3AspNet.Services.Observability;

/// <summary>Resultado de un intento de inicio de sesión, para la métrica <c>taller.logins</c>.</summary>
public enum LoginOutcome
{
    Success,
    Failed,
    LockedOut,
    TwoFactorRequired
}

/// <summary>
/// Métricas y trazas propias del taller (OpenTelemetry). Los nombres siguen las convenciones semánticas:
/// minúsculas separadas por puntos, unidad en <c>unit</c> y etiquetas con pocos valores posibles.
/// </summary>
public sealed class TallerTelemetry
{
    public const string MeterName = "G3AspNet.Taller";
    public const string ActivitySourceName = "G3AspNet";

    /// <summary>Origen de las trazas propias (por ejemplo, la generación del PDF de una factura).</summary>
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    private readonly Counter<long> repairsCreated;
    private readonly Counter<long> repairStatusChanges;
    private readonly Counter<long> invoicesGenerated;
    private readonly Histogram<double> invoiceDuration;
    private readonly Counter<long> logins;
    private readonly Counter<long> lowStockAlerts;

    public TallerTelemetry(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        repairsCreated = meter.CreateCounter<long>(
            "taller.repairs.created", unit: "{repair}", description: "Reparaciones dadas de alta.");
        repairStatusChanges = meter.CreateCounter<long>(
            "taller.repairs.status_changes", unit: "{change}", description: "Cambios de estado de las reparaciones.");
        invoicesGenerated = meter.CreateCounter<long>(
            "taller.invoices.generated", unit: "{invoice}", description: "Facturas PDF generadas.");
        invoiceDuration = meter.CreateHistogram(
            "taller.invoices.duration",
            unit: "s",
            description: "Tiempo que tarda en generarse el PDF de una factura.",
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.05, 0.1, 0.25, 0.5, 1, 2.5, 5] });
        logins = meter.CreateCounter<long>(
            "taller.logins", unit: "{attempt}", description: "Intentos de inicio de sesión por resultado.");
        lowStockAlerts = meter.CreateCounter<long>(
            "taller.spare_parts.low_stock", unit: "{event}", description: "Veces que un recambio baja de su stock mínimo.");
    }

    public void RepairCreated(RepairType type) =>
        repairsCreated.Add(1, new KeyValuePair<string, object?>("taller.repair.type", type.ToString()));

    public void RepairStatusChanged(RepairStatus from, RepairStatus to) =>
        repairStatusChanges.Add(1,
            new KeyValuePair<string, object?>("taller.repair.status.from", from.ToString()),
            new KeyValuePair<string, object?>("taller.repair.status.to", to.ToString()));

    public void InvoiceGenerated(TimeSpan elapsed)
    {
        invoicesGenerated.Add(1);
        invoiceDuration.Record(elapsed.TotalSeconds);
    }

    /// <param name="method"><c>password</c> o <c>2fa</c>.</param>
    public void Login(LoginOutcome outcome, string method) =>
        logins.Add(1,
            new KeyValuePair<string, object?>("taller.login.result", ToTag(outcome)),
            new KeyValuePair<string, object?>("taller.login.method", method));

    public void SparePartBelowMinimum() => lowStockAlerts.Add(1);

    private static string ToTag(LoginOutcome outcome) => outcome switch
    {
        LoginOutcome.Success => "success",
        LoginOutcome.Failed => "failed",
        LoginOutcome.LockedOut => "locked_out",
        LoginOutcome.TwoFactorRequired => "two_factor_required",
        _ => "unknown"
    };
}
