using System.Text.RegularExpressions;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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
        var match = Regex.Match(html, $@"<p class=""h3"">(\d+)</p>\s*<p>{Regex.Escape(label)}</p>");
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
        Assert.Contains("fetchpriority=\"high\"", html);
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
        Assert.Equal(0, Counter(html, "Con retraso"));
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

        Assert.Equal(1, Counter(html, "Pendientes"));
        Assert.Equal(0, Counter(html, "En progreso"));
        Assert.Equal(1, Counter(html, "Esperando recambios"));
        Assert.Equal(new[] { pending.Id, waiting.Id }.Order(), LinkedRepairs(html).Order());
        Assert.Contains("Recambios de tus reparaciones", html);
        Assert.DoesNotContain("href=\"/Users", html);
        Assert.DoesNotContain("Cuentas activas", html);
    }

    [Fact]
    public async Task Customer_SeesOnlyTheirVehiclesAndRepairs()
    {
        await ClearRepairsAsync();
        var open = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.InProgress);
        var ready = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        var delivered = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Delivered, 1m);
        var foreign = await factory.CreateRepairAsync("customer2", "mechanic", RepairStatus.Completed, 1m);
        var foreignPlate = await factory.WithDbAsync(db =>
            Task.FromResult(db.Vehicles.Single(vehicle => vehicle.Id == foreign.VehicleId).LicensePlate));

        var html = await HomeAsync(factory.AsCustomer());

        Assert.Contains("Pasa a recoger tu vehículo", html);
        Assert.Equal(1, Counter(html, "En el taller"));
        Assert.Equal(1, Counter(html, "Listas para recoger"));
        Assert.Equal(1, Counter(html, "Entregadas"));
        // El vehículo de la entregada no tiene nada en curso: se enlaza como su última reparación.
        Assert.Equal(new[] { open.Id, ready.Id, delivered.Id }.Order(), LinkedRepairs(html).Order());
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
        Assert.Contains("Sin reparaciones en curso.", html);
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
    public async Task CustomerWithoutVehicles_IsToldHowToStart()
    {
        var html = await HomeAsync(LoginNewAccountAsync("sincoche", RoleNames.Customer));

        Assert.Contains("Todavía no tienes vehículos en el taller", html);
        Assert.Contains("Te asociamos el vehículo.", html);
    }

    [Fact]
    public async Task NewAccount_WithoutContactData_ShowsNoEmptyContactButtons()
    {
        var html = await HomeAsync(factory.AsUser());

        Assert.DoesNotContain("href=\"tel:", html);
        Assert.DoesNotContain("wa.me", html);
        Assert.DoesNotContain("google.com/maps", html);
        Assert.DoesNotContain("href=\"/SpareParts\"", html);
        Assert.Contains("Lunes a viernes", html);
    }

    [Fact]
    public async Task NewAccount_ContactsTheWorkshopWithTheConfiguredData()
    {
        using var configured = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Taller:Telefono", "+34 910 00 00 00");
            builder.UseSetting("Taller:WhatsApp", "+34 600 00 00 00");
            builder.UseSetting("Taller:Direccion", "Calle del Taller 1, Madrid");
        });
        var client = configured.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostFormAsync("/account/login", "/account/login",
            new() { ["Username"] = "user", ["Password"] = AppFactory.UserPassword });
        login.AssertRedirectTo("/");

        var html = await (await client.GetAsync("/")).HtmlAsync();

        Assert.Matches(@"class=""btn btn-lg btn-primary"" href=""tel:\+34910000000""", html);
        Assert.Contains("href=\"https://wa.me/34600000000\"", html);
        Assert.Contains("https://www.google.com/maps/search/?api=1&query=Calle%20del%20Taller%201%2C%20Madrid", html);
    }

    [Theory]
    [InlineData(RepairStatus.Pending, "Pendiente", 3)]
    [InlineData(RepairStatus.InProgress, "En progreso", 3)]
    [InlineData(RepairStatus.WaitingParts, "Esperando recambios", 4)]
    [InlineData(RepairStatus.Completed, "Lista para recoger", 3)]
    public async Task Customer_FollowsEachRepairStepByStep(RepairStatus status, string current, int steps)
    {
        await ClearRepairsAsync();
        await factory.CreateRepairAsync("customer", "mechanic", status, 1m);

        var html = await HomeAsync(factory.AsCustomer());

        var bar = Assert.Single(Regex.Matches(html, @"<ol class=""pasos"".*?</ol>", RegexOptions.Singleline)).Value;
        Assert.Equal(steps, Regex.Matches(bar, "<li ").Count);
        var marked = Assert.Single(Regex.Matches(bar, @"aria-current=""step"".*?</li>", RegexOptions.Singleline));
        Assert.Contains($"<span class=\"paso-texto\">{current}</span>", marked.Value);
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

        Assert.Equal(7, Counter(html, "Pendientes"));
        Assert.Equal(ids.Take(5), LinkedRepairs(html));
    }

    [Fact]
    public async Task PublicPage_CountsEveryOpenRepairAsInTheWorkshop()
    {
        await ClearRepairsAsync();
        await factory.CreateRepairAsync("customer", "mechanic");
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.InProgress);
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.WaitingParts);
        await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);

        var html = await HomeAsync(Task.FromResult(factory.CreateAnonymousClient()));

        Assert.Matches(@"<strong>3</strong>\s*<span>En el taller ahora</span>", html);
    }

    [Fact]
    public async Task RepairList_FiltersWithinWhatTheAccountCanSee()
    {
        await ClearRepairsAsync();
        var own = await factory.CreateRepairAsync("customer", "mechanic");
        var ready = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        var other = await factory.CreateRepairAsync("customer2", "mechanic2");
        var mechanic = await factory.AsMechanic();

        async Task<List<int>> ListedAsync(HttpClient client, string url) =>
            LinkedRepairs(await (await client.GetAsync(url)).HtmlAsync());

        Assert.Equal(new[] { own.Id }, await ListedAsync(mechanic, "/Repairs?open=true"));
        Assert.Equal(new[] { ready.Id }, await ListedAsync(mechanic, "/Repairs?status=Completed"));
        Assert.Equal(new[] { own.Id, ready.Id }.Order(), (await ListedAsync(mechanic, "/Repairs")).Order());
        Assert.Equal(new[] { own.Id, other.Id }.Order(),
            (await ListedAsync(await factory.AsAdmin(), "/Repairs?open=true")).Order());
    }

    [Theory]
    [InlineData("admin", "open=true", "status=Completed")]
    [InlineData("mechanic", "status=Pending", "status=InProgress", "status=WaitingParts", "open=true")]
    [InlineData("customer", "status=Delivered")]
    public async Task HomeLinks_OpenTheFilteredRepairList(string role, params string[] filters)
    {
        var client = role switch
        {
            "admin" => factory.AsAdmin(),
            "mechanic" => factory.AsMechanic(),
            _ => factory.AsCustomer()
        };

        var html = await HomeAsync(client);

        foreach (var filter in filters)
        {
            Assert.Contains($"href=\"/Repairs?{filter}\"", html, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task DeliverConfirmation_KeepsThePlateOutOfTheScript()
    {
        await ClearRepairsAsync();
        var ready = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        const string plate = "13'57VWX";
        await factory.WithDbAsync(async db =>
        {
            db.Vehicles.Single(vehicle => vehicle.Id == ready.VehicleId).LicensePlate = plate;
            await db.SaveChangesAsync();
        });

        var html = await HomeAsync(factory.AsAdmin());

        Assert.Contains("onsubmit=\"return confirm(this.dataset.confirm);\"", html);
        Assert.Contains($"data-confirm=\"¿Marcar como entregada la reparación del vehículo {plate}?", html);
    }

    private Task OpenedDaysAgoAsync(Repair repair, int days) => factory.WithDbAsync(async db =>
    {
        db.Repairs.Single(item => item.Id == repair.Id).OpenedAt = DateTime.UtcNow.AddDays(-days);
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Admin_CountsOpenRepairsOlderThanTheThreshold()
    {
        await ClearRepairsAsync();
        var recent = await factory.CreateRepairAsync("customer", "mechanic");
        var late = await factory.CreateRepairAsync("customer2", "mechanic", RepairStatus.InProgress);
        var closed = await factory.CreateRepairAsync("customer3", "mechanic", RepairStatus.Completed, 1m);
        await OpenedDaysAgoAsync(recent, 5); // justo en el umbral: todavía no es un retraso
        await OpenedDaysAgoAsync(late, 6);
        await OpenedDaysAgoAsync(closed, 30);

        var html = await HomeAsync(factory.AsAdmin());

        Assert.Equal(1, Counter(html, "Con retraso"));
        // Solo la atrasada y abierta: una vez para escritorio y otra para móvil.
        Assert.Equal(2, Regex.Matches(html, @"\(con retraso\)").Count);
        Assert.Contains("hace 6 d", html);
    }

    [Fact]
    public async Task Admin_MarksVehiclesWithSeveralOpenRepairs_AndShowsEveryMechanicsLoad()
    {
        await ClearRepairsAsync();
        var first = await factory.CreateRepairAsync("customer", "mechanic");
        var second = await factory.CreateRepairAsync("customer", "mechanic");
        await factory.WithDbAsync(db => db.Repairs.Where(item => item.Id == second.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.VehicleId, first.VehicleId)));

        var html = await HomeAsync(factory.AsAdmin());

        Assert.Contains("2 abiertas", html);
        Assert.Contains("Reparaciones abiertas de Mecánico Demo", html);
        // Los mecánicos sin trabajo también aparecen.
        Assert.Contains("Reparaciones abiertas de Elena Navarro", html);
        Assert.Matches(@"aria-label=""Reparaciones por estado\. Pendientes: 2,", html);
        Assert.Contains("lib/chart.js/dist/chart.umd.min.js", html);
    }

    [Fact]
    public async Task Admin_CanContactTheOwnerAndDeliverFromTheHomePage()
    {
        await ClearRepairsAsync();
        var repair = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        var admin = await factory.AsAdmin();
        var html = await HomeAsync(factory.AsAdmin());

        Assert.Contains("href=\"mailto:customer@g3.local?subject=", html);
        Assert.Contains($"action=\"/Repairs/Deliver/{repair.Id}\"", html);

        var response = await admin.PostForm($"/repairs/deliver/{repair.Id}", new() { ["returnUrl"] = "/" });

        response.AssertRedirectTo("/");
        Assert.Equal(RepairStatus.Delivered, (await factory.GetRepairAsync(repair.Id)).Status);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("//example.com/")]
    [InlineData("/\\example.com/")]
    public async Task Deliver_IgnoresReturnUrlsOutsideTheApplication(string returnUrl)
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);

        var response = await (await factory.AsAdmin())
            .PostForm($"/repairs/deliver/{repair.Id}", new() { ["returnUrl"] = returnUrl });

        response.AssertRedirectTo($"/Repairs/Details/{repair.Id}");
    }

    [Fact]
    public async Task OnlyTheAdminSeesTheChartScripts()
    {
        var html = await HomeAsync(factory.AsMechanic());

        Assert.DoesNotContain("chart.umd", html);
    }

    private static bool HasForm(string html, string action, int id) =>
        html.Contains($"action=\"/Repairs/{action}/{id}\"");

    [Fact]
    public async Task Mechanic_NextJobIsTheOldestPendingRepair()
    {
        await ClearRepairsAsync();
        var newer = await factory.CreateRepairAsync("customer", "mechanic");
        var older = await factory.CreateRepairAsync("customer2", "mechanic");
        var started = await factory.CreateRepairAsync("customer3", "mechanic", RepairStatus.InProgress);
        await OpenedDaysAgoAsync(older, 4);
        await OpenedDaysAgoAsync(started, 9);

        var html = await HomeAsync(factory.AsMechanic());

        var card = Regex.Match(html, @"id=""siguiente-titulo"".*?</section>", RegexOptions.Singleline).Value;
        Assert.Equal([older.Id], LinkedRepairs(card));
        Assert.True(HasForm(card, "Start", older.Id));
        Assert.False(HasForm(card, "Start", newer.Id));
    }

    [Theory]
    [InlineData(RepairStatus.Pending, 0, new[] { "Start" })]
    [InlineData(RepairStatus.InProgress, 2, new[] { "Complete", "WaitForParts" })]
    [InlineData(RepairStatus.InProgress, 0, new[] { "WaitForParts" })]
    [InlineData(RepairStatus.WaitingParts, 0, new[] { "Start" })]
    public async Task Mechanic_RowsOfferOnlyTheAllowedActions(RepairStatus status, int hours, string[] expected)
    {
        await ClearRepairsAsync();
        var repair = await factory.CreateRepairAsync("customer", "mechanic", status, hours);

        var html = await HomeAsync(factory.AsMechanic());

        var table = Regex.Match(html, @"<table.*?</table>", RegexOptions.Singleline).Value;
        Assert.Equal(expected, new[] { "Complete", "Deliver", "Start", "WaitForParts" }
            .Where(action => HasForm(table, action, repair.Id)));
        // Sin horas no se puede terminar: en su lugar se ofrece apuntarlas.
        Assert.Equal(status == RepairStatus.InProgress && hours == 0, table.Contains("Apuntar horas"));
    }

    [Fact]
    public async Task Mechanic_ChangesTheStatusFromTheHomePageAndStaysThere()
    {
        await ClearRepairsAsync();
        var repair = await factory.CreateRepairAsync("customer", "mechanic", laborHours: 1m);
        var mechanic = await factory.AsMechanic();

        foreach (var (action, status) in new[]
                 {
                     ("start", RepairStatus.InProgress),
                     ("waitforparts", RepairStatus.WaitingParts),
                     ("start", RepairStatus.InProgress),
                     ("complete", RepairStatus.Completed)
                 })
        {
            var response = await mechanic.PostForm($"/repairs/{action}/{repair.Id}", new() { ["returnUrl"] = "/" });

            response.AssertRedirectTo("/");
            Assert.Equal(status, (await factory.GetRepairAsync(repair.Id)).Status);
        }
    }

    [Fact]
    public async Task Mechanic_SeesTheStockOfThePartsInTheirOpenRepairs()
    {
        await ClearRepairsAsync();
        var used = await factory.CreateSparePartAsync(stock: 10);
        var foreign = await factory.CreateSparePartAsync(stock: 10);
        var closed = await factory.CreateSparePartAsync(stock: 10);
        var own = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.InProgress);
        var other = await factory.CreateRepairAsync("customer", "mechanic2", RepairStatus.InProgress);
        var done = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.Completed, 1m);
        await factory.AddPartAsync(own.Id, used.Id, 10);
        await factory.AddPartAsync(other.Id, foreign.Id, 1);
        await factory.AddPartAsync(done.Id, closed.Id, 1);

        var html = await HomeAsync(factory.AsMechanic());

        Assert.Contains($"href=\"/SpareParts/Details/{used.Id}\"", html);
        Assert.Contains("Sin stock", html);
        Assert.DoesNotContain($"href=\"/SpareParts/Details/{foreign.Id}\"", html);
        Assert.DoesNotContain($"href=\"/SpareParts/Details/{closed.Id}\"", html);
    }
}
