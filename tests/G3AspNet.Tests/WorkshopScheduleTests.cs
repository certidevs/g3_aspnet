using System.Globalization;
using G3AspNet.Services;
using Microsoft.Extensions.Options;

namespace G3AspNet.Tests;

/// <summary>Hora del taller, horario y retrasos, con el reloj fijado.</summary>
public sealed class WorkshopScheduleTests
{
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Fixed<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private static readonly DayOfWeek[] Weekdays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    private static WorkshopClock Clock(string utc, int threshold = 5) => new(
        new FixedTime(DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture)),
        new Fixed<DashboardOptions>(new DashboardOptions { DiasRetraso = threshold }));

    private static ScheduleStatus At(string utc, params string[] holidays) => new WorkshopSchedule(
        Clock(utc),
        new Fixed<WorkshopOptions>(new WorkshopOptions
        {
            Horario =
            [
                new() { Etiqueta = "Lunes a viernes", Dias = [.. Weekdays], Abre = new(8, 0), Cierra = new(19, 0) },
                new() { Etiqueta = "Sábados", Dias = [DayOfWeek.Saturday], Abre = new(9, 0), Cierra = new(14, 0) },
                new() { Etiqueta = "Domingos y festivos", Dias = [DayOfWeek.Sunday] }
            ],
            Festivos = holidays.Select(day => DateOnly.Parse(day, CultureInfo.InvariantCulture)).ToList()
        })).Current();

    private static string Today(ScheduleStatus status) => Assert.Single(status.Rows, row => row.IsToday).Label;

    [Theory]
    // Invierno (UTC+1): lunes 30 de noviembre de 2026.
    [InlineData("2026-11-30T06:59:00Z", false)]
    [InlineData("2026-11-30T07:00:00Z", true)]
    [InlineData("2026-11-30T17:59:00Z", true)]
    [InlineData("2026-11-30T18:00:00Z", false)]
    // Verano (UTC+2): lunes 30 de marzo de 2026, tras el cambio de hora.
    [InlineData("2026-03-30T05:59:00Z", false)]
    [InlineData("2026-03-30T06:00:00Z", true)]
    [InlineData("2026-03-30T17:00:00Z", false)]
    // Sábado y domingo.
    [InlineData("2026-12-05T12:59:00Z", true)]
    [InlineData("2026-12-05T13:00:00Z", false)]
    [InlineData("2026-12-06T10:00:00Z", false)]
    public void IsOpen_FollowsTheMadridSchedule(string utc, bool open) => Assert.Equal(open, At(utc).IsOpen);

    [Theory]
    [InlineData("2026-11-30T10:00:00Z", "Lunes a viernes")]
    [InlineData("2026-12-05T10:00:00Z", "Sábados")]
    [InlineData("2026-12-06T10:00:00Z", "Domingos y festivos")]
    // Viernes por la noche en UTC ya es sábado en Madrid.
    [InlineData("2026-12-04T23:30:00Z", "Sábados")]
    public void Today_IsHighlighted(string utc, string row) => Assert.Equal(row, Today(At(utc)));

    [Fact]
    public void Holiday_IsClosedAndHighlightsTheClosedRow()
    {
        var status = At("2026-12-08T10:00:00Z", "2026-12-08");

        Assert.False(status.IsOpen);
        Assert.Equal("Domingos y festivos", Today(status));
    }

    [Fact]
    public void Rows_ShowTheHoursOrClosed() => Assert.Equal(
        ["8:00 – 19:00", "9:00 – 14:00", "Cerrado"], At("2026-11-30T10:00:00Z").Rows.Select(row => row.Hours));

    [Fact]
    public void WithoutSchedule_ThereAreNoRowsAndItIsClosed()
    {
        var status = new WorkshopSchedule(
            Clock("2026-11-30T10:00:00Z"), new Fixed<WorkshopOptions>(new WorkshopOptions())).Current();

        Assert.False(status.IsOpen);
        Assert.Empty(status.Rows);
    }

    [Theory]
    // Se cuentan días de calendario en Madrid: 23:30 UTC ya es el día siguiente.
    [InlineData("2026-11-30T09:00:00Z", "hoy")]
    [InlineData("2026-11-29T23:30:00Z", "hoy")]
    [InlineData("2026-11-29T22:30:00Z", "hace 1 d")]
    [InlineData("2026-11-27T12:00:00Z", "hace 3 d")]
    [InlineData("2026-12-02T12:00:00Z", "hoy")]
    public void Ago_CountsCalendarDays(string opened, string expected) => Assert.Equal(
        expected,
        Clock("2026-11-30T10:00:00Z").Ago(DateTime.Parse(opened, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal)));

    [Theory]
    [InlineData("2026-11-24T22:59:00Z", true)] // hace 6 días en Madrid
    [InlineData("2026-11-24T23:00:00Z", false)] // hace 5: en el umbral
    public void DelayCutoff_AgreesWithIsDelayed(string opened, bool delayed)
    {
        var clock = Clock("2026-11-30T10:00:00Z");
        var openedUtc = DateTime.Parse(opened, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

        Assert.Equal(delayed, clock.IsDelayed(openedUtc));
        Assert.Equal(delayed, openedUtc < clock.DelayCutoffUtc());
    }
}
