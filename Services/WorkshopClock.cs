using Microsoft.Extensions.Options;

namespace G3AspNet.Services;

/// <summary>
/// Fechas vistas desde el taller (hora de Madrid), con independencia de la zona del servidor.
/// La base de datos guarda las fechas en UTC.
/// </summary>
public sealed class WorkshopClock(TimeProvider time, IOptionsMonitor<DashboardOptions> options)
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public int DelayThresholdDays => options.CurrentValue.DiasRetraso;

    /// <summary>Hora actual en el taller.</summary>
    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(time.GetUtcNow().UtcDateTime, Zone);

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>Días de calendario transcurridos desde una fecha; nunca negativos.</summary>
    public int DaysSince(DateTime utc) => Math.Max(0, (Now.Date - ToLocal(utc).Date).Days);

    /// <summary>«hoy» o «hace 3 d».</summary>
    public string Ago(DateTime utc)
    {
        var days = DaysSince(utc);
        return days == 0 ? "hoy" : $"hace {days} d";
    }

    public bool IsDelayed(DateTime openedUtc) => DaysSince(openedUtc) > DelayThresholdDays;

    /// <summary>
    /// Las reparaciones abiertas antes de este instante (UTC) están retrasadas.
    /// Es <see cref="IsDelayed"/> expresado de forma que se pueda consultar en la base de datos.
    /// </summary>
    public DateTime DelayCutoffUtc() => TimeZoneInfo.ConvertTimeToUtc(
        DateTime.SpecifyKind(Now.Date.AddDays(-DelayThresholdDays), DateTimeKind.Unspecified), Zone);
}
