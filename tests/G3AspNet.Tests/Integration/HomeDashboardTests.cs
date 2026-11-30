using System.Text.RegularExpressions;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace G3AspNet.Tests.Integration;

/// <summary>La portada cambia según el rol y no muestra datos que la cuenta no pueda consultar.</summary>
public sealed class HomeDashboardTests : IDisposable
{
    // Cada prueba usa su propia base: las cifras y las listas dependen de todo su contenido.
    private readonly AppFactory factory = new();

    public void Dispose() => factory.Dispose();

    private static async Task<string> HomeAsync(Task<HttpClient> client) =>
        await (await (await client).GetAsync("/")).HtmlAsync();

    private static List<int> LinkedRepairs(string html) => Regex
        .Matches(html, @"href=""/Repairs/Details/(\d+)""")
        .Select(match => int.Parse(match.Groups[1].Value))
        .Distinct()
        .ToList();

    private static int Counter(string html, string label)
    {
        var match = Regex.Match(html, $@"<strong>(\d+)</strong>\s*<span>{Regex.Escape(label)}</span>");
        Assert.True(match.Success, $"No aparece la cifra «{label}».");
        return int.Parse(match.Groups[1].Value);
    }

    /// <summary>Deja la base sin reparaciones, para que las listas contengan solo las de la prueba.</summary>
    private Task ClearRepairsAsync() => factory.WithDbAsync(async db =>
    {
        db.RepairParts.RemoveRange(db.RepairParts);
        db.Repairs.RemoveRange(db.Repairs);
        await db.SaveChangesAsync();
    });

    private async Task<HttpClient> LoginNewAccountAsync(string username, string role)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = username,
                Email = $"{username}@taller.local",
                DisplayName = username,
                EmailConfirmed = true,
                IsActive = true
            };
            Assert.True((await users.CreateAsync(user, "Nuevo1234!")).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        }

        return await factory.LoginAsync(username, "Nuevo1234!");
    }

    [Fact]
    public async Task Anonymous_SeesThePublicPage()
    {
        var html = await HomeAsync(Task.FromResult(factory.CreateAnonymousClient()));

        Assert.Contains("Nuestros servicios", html);
        Assert.Contains("Crear cuenta", html);
        Assert.DoesNotContain("Hola,", html);
        Assert.Empty(LinkedRepairs(html));
    }

    [Fact]
    public async Task Admin_SeesTheWholeWorkshop()
    {
        await ClearRepairsAsync();
        var first = await factory.CreateRepairAsync("customer", "mechanic");
        var second = await factory.CreateRepairAsync("customer2", "mechanic2", RepairStatus.InProgress);
        var ready = await factory.CreateRepairAsync("customer3", "mechanic3", RepairStatus.Completed, 1m);
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Delivered, 1m);

        var html = await HomeAsync(factory.AsAdmin());

        Assert.Contains("Hola, Administrador", html);
        Assert.Equal(2, Counter(html, "Reparaciones abiertas"));
        Assert.Equal(1, Counter(html, "Listas para entregar"));
        Assert.Equal(8, Counter(html, "Cuentas activas"));
        Assert.Equal(new[] { first.Id, second.Id, ready.Id }.Order(), LinkedRepairs(html).Order());
        Assert.Contains("href=\"/Users/Create\"", html);
        Assert.Contains("Recambios por reponer", html);
    }

    [Fact]
    public async Task Mechanic_SeesOnlyTheirOpenRepairs()
    {
        await ClearRepairsAsync();
        var pending = await factory.CreateRepairAsync("customer", "mechanic");
        var waiting = await factory.CreateRepairAsync("customer2", "mechanic", RepairStatus.WaitingParts);
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        await factory.CreateRepairAsync("customer", "mechanic2");

        var html = await HomeAsync(factory.AsMechanic());

        Assert.Equal(1, Counter(html, "Pendientes de empezar"));
        Assert.Equal(0, Counter(html, "En progreso"));
        Assert.Equal(1, Counter(html, "Esperando recambios"));
        Assert.Equal(new[] { pending.Id, waiting.Id }.Order(), LinkedRepairs(html).Order());
        Assert.Contains("Recambios por reponer", html);
        Assert.DoesNotContain("href=\"/Users", html);
        Assert.DoesNotContain("Cuentas activas", html);
    }

    [Fact]
    public async Task Customer_SeesOnlyTheirVehiclesAndRepairs()
    {
        await ClearRepairsAsync();
        var open = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.InProgress);
        var ready = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Delivered, 1m);
        var foreign = await factory.CreateRepairAsync("customer2", "mechanic", RepairStatus.Completed, 1m);
        var foreignPlate = await factory.WithDbAsync(db =>
            Task.FromResult(db.Vehicles.Single(vehicle => vehicle.Id == foreign.VehicleId).LicensePlate));

        var html = await HomeAsync(factory.AsCustomer());

        Assert.Contains("Pasa a recoger tu vehículo", html);
        Assert.Equal(1, Counter(html, "En el taller"));
        Assert.Equal(1, Counter(html, "Listos para recoger"));
        Assert.Equal(1, Counter(html, "Entregadas"));
        Assert.Equal(new[] { open.Id, ready.Id }.Order(), LinkedRepairs(html).Order());
        Assert.Contains("1234ABC", html);
        Assert.DoesNotContain(foreignPlate, html);
        Assert.DoesNotContain("Recambios por reponer", html);
        Assert.DoesNotContain("href=\"/Repairs/Create\"", html);
    }

    [Fact]
    public async Task Customer_WithoutFinishedRepairs_GetsNoPickupNotice()
    {
        await ClearRepairsAsync();

        var html = await HomeAsync(factory.AsCustomer());

        Assert.DoesNotContain("Pasa a recoger", html);
        Assert.Contains("No tienes ningún vehículo en reparación.", html);
    }

    [Fact]
    public async Task NewAccount_IsToldHowToBecomeACustomer()
    {
        var html = await HomeAsync(factory.AsUser());

        Assert.Contains("Todavía no tienes vehículos en el taller", html);
        Assert.Empty(LinkedRepairs(html));
        Assert.DoesNotContain("Recambios por reponer", html);
        Assert.DoesNotContain("href=\"/Repairs/Create\"", html);
    }

    [Fact]
    public async Task CustomerWithoutVehicles_SeesTheCustomerPage()
    {
        var html = await HomeAsync(LoginNewAccountAsync("sincoche", RoleNames.Customer));

        Assert.Equal(0, Counter(html, "Mis vehículos"));
        Assert.DoesNotContain("Todavía no tienes vehículos en el taller", html);
    }

    [Fact]
    public async Task Lists_ShowTheOldestFiveRepairs()
    {
        await ClearRepairsAsync();
        var ids = new List<int>();
        for (var daysAgo = 7; daysAgo > 0; daysAgo--)
        {
            var repair = await factory.CreateRepairAsync("customer", "mechanic");
            await factory.WithDbAsync(async db =>
            {
                db.Repairs.Single(item => item.Id == repair.Id).OpenedAt = DateTime.UtcNow.AddDays(-daysAgo);
                await db.SaveChangesAsync();
            });
            ids.Add(repair.Id);
        }

        var html = await HomeAsync(factory.AsMechanic());

        Assert.Equal(7, Counter(html, "Pendientes de empezar"));
        Assert.Equal(ids.Take(5), LinkedRepairs(html));
    }
}
