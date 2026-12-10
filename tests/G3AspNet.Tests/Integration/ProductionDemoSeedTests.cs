using System.Net;
using System.Text;
using G3AspNet.Data;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace G3AspNet.Tests.Integration;

/// <summary>
/// Verifica el sembrado realista de producción (<c>SeedData:Profile=Production</c>), su convivencia
/// con un administrador previo en Cloud SQL, la protección de contraseñas y la configuración fiscal/contacto.
/// </summary>
public sealed class ProductionDemoSeedTests : IDisposable
{
    private const string SecretDemoPassword = "ClaveSecretaG3-2026!";
    private const string ExistingAdminPassword = "AdminReal-2026!";

    private readonly string dbPath = Path.Combine(Path.GetTempPath(), $"g3-proddemo-{Guid.NewGuid():N}.db");

    private WebApplicationFactory<Program> StartProduction(Dictionary<string, string>? settings = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={dbPath}");
            foreach (var (key, value) in settings ?? [])
            {
                builder.UseSetting(key, value);
            }
        });

        _ = factory.Services;
        return factory;
    }

    [Fact]
    public async Task ProductionDemo_SeedsRealisticWorkshopEvenWhenAdminAlreadyExists_AndServesFullUiAndPdf()
    {
        // 1. Primer arranque en Cloud SQL: solo existe la cuenta real del administrador.
        using (StartProduction(new()
        {
            ["AdminAccount:UserName"] = "ivan.admin",
            ["AdminAccount:Email"] = "ivan@empresa.es",
            ["AdminAccount:Password"] = ExistingAdminPassword
        }))
        {
        }

        // 2. Despliegue posterior con el perfil demo de producción y contraseña desde Secret Manager.
        var demoSettings = new Dictionary<string, string>
        {
            ["SeedData:Enabled"] = "true",
            ["SeedData:Profile"] = "Production",
            ["SeedData:Password"] = SecretDemoPassword
        };

        using (var app = StartProduction(demoSettings))
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            // La cuenta real previa sigue intacta con su propia contraseña.
            var realAdmin = await users.FindByNameAsync("ivan.admin");
            Assert.NotNull(realAdmin);
            Assert.True(await users.CheckPasswordAsync(realAdmin, ExistingAdminPassword));

            // Se han creado las 12 cuentas realistas más el admin existente.
            Assert.Equal(13, await db.Users.CountAsync());
            Assert.Equal(13, await db.Vehicles.CountAsync());
            Assert.Equal(18, await db.SpareParts.CountAsync());
            Assert.Equal(24, await db.Repairs.CountAsync());

            // Matrículas españolas DGT vigentes (4 cifras + 3 consonantes sin Ñ ni Q) y VIN ISO 3779 (17 chars sin I, O, Q).
            var vehicles = await db.Vehicles.ToListAsync();
            Assert.All(vehicles, v =>
            {
                Assert.Matches("^[0-9]{4}[BCDFGHJKLMNPRSTVWXYZ]{3}$", v.LicensePlate);
                Assert.Matches("^[A-HJ-NPR-Z0-9]{17}$", v.VIN);
            });

            // Stock coherente sin negativos y con alertas de reposición activas.
            var parts = await db.SpareParts.ToListAsync();
            Assert.All(parts, p => Assert.True(p.Stock >= 0));
            Assert.Equal(4, parts.Count(p => p.IsLowStock));
            Assert.Contains(parts, p => p.Stock == 0);

            // Reparaciones en los 5 estados posibles y coherencia de fechas y kilometraje.
            var repairs = await db.Repairs.Include(r => r.Vehicle).ToListAsync();
            foreach (var status in Enum.GetValues<RepairStatus>())
            {
                Assert.Contains(repairs, r => r.Status == status);
            }

            Assert.All(repairs, r =>
            {
                Assert.True(r.MileageAtEntry <= r.Vehicle.Mileage);
                if (r.IsClosed)
                {
                    Assert.NotNull(r.CompletedAt);
                    Assert.True(r.LaborHours > 0);
                }
                else
                {
                    Assert.Null(r.CompletedAt);
                    Assert.Null(r.DeliveredAt);
                }

                if (r.Status == RepairStatus.Delivered)
                {
                    Assert.NotNull(r.DeliveredAt);
                    Assert.True(r.DeliveredAt >= r.CompletedAt);
                }
            });

            // Portada pública muestra cifras reales (> 0).
            var anon = app.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });
            var publicHtml = await (await anon.GetAsync("/")).HtmlAsync();
            Assert.Matches(@"<strong>13</strong>\s*<span>Vehículos atendidos</span>", publicHtml);
            Assert.Matches(@"<strong>15</strong>\s*<span>Reparaciones terminadas</span>", publicHtml);
            Assert.Matches(@"<strong>9</strong>\s*<span>En el taller ahora</span>", publicHtml);

            // Login real con la contraseña secreta en los cuatro roles y validación de appsettings.Production.json.
            var userClient = await LoginAsync(app, "andrea.castro", SecretDemoPassword);
            var newAccountHtml = await (await userClient.GetAsync("/")).HtmlAsync();
            Assert.Contains("href=\"tel:+34910482710\"", newAccountHtml);
            Assert.Contains("href=\"https://wa.me/34600112030\"", newAccountHtml);
            Assert.Contains("Calle%20de%20Alcal%C3%A1%20418", newAccountHtml);

            var customerClient = await LoginAsync(app, "laura.sanchez", SecretDemoPassword);
            var closedRepair = repairs.First(r => r.Vehicle.LicensePlate == "4821KRT" && r.IsClosed);
            var pdfResponse = await customerClient.GetAsync($"/repairs/invoice/{closedRepair.Id}");
            Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
            var pdfBytes = await pdfResponse.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
        }

        // 3. Tercer arranque: idempotencia total (no duplica ni pisa datos).
        using (var restarted = StartProduction(demoSettings))
        {
            using var scope = restarted.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(13, await db.Users.CountAsync());
            Assert.Equal(13, await db.Vehicles.CountAsync());
            Assert.Equal(18, await db.SpareParts.CountAsync());
            Assert.Equal(24, await db.Repairs.CountAsync());
        }
    }

    [Fact]
    public async Task ProductionDemo_WithoutCustomPassword_SeedsAutomaticallyWithDefaultPassword()
    {
        using var app = StartProduction(new()
        {
            ["SeedData:Enabled"] = "true",
            ["SeedData:Profile"] = "Production",
            ["SeedData:Password"] = ""
        });

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(12, await db.Users.CountAsync());
        Assert.Equal(13, await db.Vehicles.CountAsync());
        Assert.Equal(18, await db.SpareParts.CountAsync());
        Assert.Equal(24, await db.Repairs.CountAsync());

        var adminClient = await LoginAsync(app, "carlos.mendoza", ProductionDemoSeed.DefaultPassword);
        var dashboardHtml = await (await adminClient.GetAsync("/")).HtmlAsync();
        Assert.Contains("Carlos Mendoza Ruiz", dashboardHtml);
    }

    [Fact]
    public void ProductionDemo_WeakPassword_StopsStartupWithoutLeakingIt()
    {
        const string weak = "corta";
        var error = Assert.ThrowsAny<Exception>(() => StartProduction(new()
        {
            ["SeedData:Enabled"] = "true",
            ["SeedData:Profile"] = "Production",
            ["SeedData:Password"] = weak
        }));

        Assert.Contains("usuario demo", error.ToString());
        Assert.DoesNotContain(weak, error.Message);
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> app, string username, string password)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("https://localhost") // Cookie SecurePolicy.Always en Production exige HTTPS.
        });

        var response = await client.PostFormAsync("/account/login", "/account/login", new()
        {
            ["Username"] = username,
            ["Password"] = password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(dbPath) + "*"))
        {
            try { File.Delete(file); } catch (IOException) { }
        }
    }
}
