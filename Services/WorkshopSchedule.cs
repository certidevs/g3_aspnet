using Microsoft.Extensions.Options;

namespace G3AspNet.Services;

/// <summary>Horario del taller visto ahora mismo.</summary>
public sealed record ScheduleStatus(bool IsOpen, IReadOnlyList<ScheduleRow> Rows);

public sealed record ScheduleRow(string Label, string Hours, bool IsToday);

/// <summary>Calcula en el servidor, con la hora de Madrid, qué día es hoy y si el taller está abierto.</summary>
public sealed class WorkshopSchedule(WorkshopClock clock, IOptionsMonitor<WorkshopOptions> options)
{
    public ScheduleStatus Current()
    {
        var workshop = options.CurrentValue;
        var now = clock.Now;
        var isHoliday = workshop.Festivos.Contains(DateOnly.FromDateTime(now));

        // En festivo se destaca la fila de cierre; el resto de días, la que incluye hoy.
        var today = isHoliday
            ? workshop.Horario.FirstOrDefault(entry => entry.Abre is null || entry.Cierra is null)
            : workshop.Horario.FirstOrDefault(entry => entry.Dias.Contains(now.DayOfWeek));

        var time = TimeOnly.FromDateTime(now);
        var isOpen = !isHoliday && today is { Abre: { } opens, Cierra: { } closes } &&
                     time >= opens && time < closes;

        var rows = workshop.Horario
            .Select(entry => new ScheduleRow(
                entry.Etiqueta,
                entry is { Abre: { } from, Cierra: { } to } ? $"{from:H\\:mm} – {to:H\\:mm}" : "Cerrado",
                entry == today))
            .ToList();

        return new ScheduleStatus(isOpen, rows);
    }
}
