using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using G3AspNet.Services.Observability;
using Microsoft.Extensions.DependencyInjection;

namespace G3AspNet.Tests.Integration;

/// <summary>Métricas de negocio del taller: se emiten al recorrer los flujos reales de la aplicación.</summary>
public sealed class TallerTelemetryTests : IClassFixture<AppFactory>, IDisposable
{
    private readonly AppFactory factory;
    private readonly MeterListener listener = new();
    private readonly ConcurrentQueue<Measurement> measurements = new();

    private sealed record Measurement(string Instrument, double Value, IReadOnlyDictionary<string, object?> Tags);

    public TallerTelemetryTests(AppFactory factory)
    {
        this.factory = factory;

        // Solo escucha el medidor de esta instancia de la app: otras factorías de prueba usan el mismo nombre.
        var meterFactory = factory.Services.GetRequiredService<IMeterFactory>();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == TallerTelemetry.MeterName && ReferenceEquals(instrument.Meter.Scope, meterFactory))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        listener.Start();
    }

    public void Dispose() => listener.Dispose();

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, object?>();
        foreach (var (key, tagValue) in tags)
        {
            copy[key] = tagValue;
        }

        measurements.Enqueue(new Measurement(instrument.Name, value, copy));
    }

    private IEnumerable<Measurement> Of(string instrument) => measurements.Where(m => m.Instrument == instrument);

    [Fact]
    public async Task CreatingAndStartingARepair_CountsTheCreationAndTheStatusChange()
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic");
        var mechanic = await factory.AsMechanic();

        (await mechanic.PostForm($"/repairs/start/{repair.Id}")).AssertRedirectTo($"/Repairs/Details/{repair.Id}");

        Assert.Contains(Of("taller.repairs.created"), m =>
            Equals(m.Tags["taller.repair.type"], nameof(RepairType.OilChange)));
        Assert.Contains(Of("taller.repairs.status_changes"), m =>
            Equals(m.Tags["taller.repair.status.from"], nameof(RepairStatus.Pending)) &&
            Equals(m.Tags["taller.repair.status.to"], nameof(RepairStatus.InProgress)));
    }

    [Fact]
    public async Task WrongPassword_IsCountedAsFailedLogin()
    {
        var user = await factory.CreateAccountAsync(RoleNames.Customer);
        var client = factory.CreateAnonymousClient();

        await client.PostFormAsync("/account/login", "/account/login", new()
        {
            ["Username"] = user.UserName!,
            ["Password"] = "Contraseña-Incorrecta-1"
        });

        Assert.Contains(Of("taller.logins"), m =>
            Equals(m.Tags["taller.login.result"], "failed") && Equals(m.Tags["taller.login.method"], "password"));
    }

    [Fact]
    public async Task DownloadingAnInvoice_RecordsCountAndDuration()
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);

        var response = await (await factory.AsAdmin()).GetAsync($"/repairs/invoice/{repair.Id}");

        response.EnsureSuccessStatusCode();
        Assert.Contains(Of("taller.invoices.generated"), m => m.Value == 1);
        Assert.Contains(Of("taller.invoices.duration"), m => m.Value > 0);
    }

    [Fact]
    public async Task SparePartFallingToItsMinimum_IsCountedOnce()
    {
        var part = await factory.CreateSparePartAsync(stock: 4, minStock: 2);
        var repair = await factory.CreateRepairAsync("customer", "mechanic");
        var before = Of("taller.spare_parts.low_stock").Count();

        await factory.AddPartAsync(repair.Id, part.Id, 1); // 4 → 3: aún por encima
        await factory.AddPartAsync(repair.Id, part.Id, 1); // 3 → 2: cruza el mínimo
        await factory.AddPartAsync(repair.Id, part.Id, 1); // 2 → 1: ya estaba por debajo

        Assert.Equal(before + 1, Of("taller.spare_parts.low_stock").Count());
    }
}
