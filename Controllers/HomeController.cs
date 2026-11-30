using G3AspNet.Data;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using G3AspNet.Utilities;
using G3AspNet.ViewModels.Errors;
using G3AspNet.ViewModels.Home;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace G3AspNet.Controllers;

/// <summary>Página de inicio, distinta para cada perfil, y vistas de error.</summary>
[AllowAnonymous]
public sealed class HomeController(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager) : Controller
{
    private const int ListSize = 5;
    private const string ReadyListId = "listas-terminadas";
    private const string OpenListId = "reparaciones-abiertas";

    /// <summary>Sin sesión muestra la portada pública; con sesión, el resumen del perfil.</summary>
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return View("Dashboard", await BuildDashboardAsync());
        }

        // Cifras agregadas: no exponen datos personales, por eso la portada puede ser pública.
        ViewData["Vehicles"] = await context.Vehicles.CountAsync();
        ViewData["Repairs"] = await context.Repairs.CountAsync(r => r.Status == RepairStatus.Completed || r.Status == RepairStatus.Delivered);
        ViewData["InProgress"] = await context.Repairs.CountAsync(r => r.Status == RepairStatus.InProgress);
        ViewData["SpareParts"] = await context.SpareParts.CountAsync();
        return View();
    }

    private async Task<DashboardViewModel> BuildDashboardAsync()
    {
        var user = await userManager.GetUserAsync(User);
        var name = user?.DisplayName ?? user?.UserName ?? "";

        // Misma precedencia que la visibilidad de las reparaciones: Admin, Mechanic y el resto.
        if (User.IsInRole(RoleNames.Admin))
        {
            return await BuildAdminDashboardAsync(name);
        }

        return User.IsInRole(RoleNames.Mechanic)
            ? await BuildMechanicDashboardAsync(name)
            : await BuildOwnerDashboardAsync(name);
    }

    private async Task<DashboardViewModel> BuildAdminDashboardAsync(string name)
    {
        var byStatus = await CountByStatusAsync();
        var lowStock = LowStockQuery();

        return new DashboardViewModel
        {
            Audience = DashboardAudience.Admin,
            DisplayName = name,
            Counters =
            [
                new("Reparaciones abiertas", OpenCount(byStatus), "fa-gears", DashboardTone.Primary,
                    Url.Action("Index", "Repairs")),
                new("Listas para entregar", byStatus.GetValueOrDefault(RepairStatus.Completed), "fa-circle-check",
                    DashboardTone.Success, $"#{ReadyListId}"),
                new("Recambios con stock bajo", await lowStock.CountAsync(), "fa-triangle-exclamation",
                    DashboardTone.Danger, Url.Action("Index", "SpareParts", new { lowStock = true })),
                new("Cuentas activas", await context.Users.CountAsync(account => account.IsActive), "fa-users",
                    DashboardTone.Secondary, Url.Action("Index", "Users"))
            ],
            RepairLists =
            [
                new(ReadyListId, "Pendientes de entregar al cliente", "No hay vehículos esperando entrega.",
                    await ReadyRepairsAsync()),
                new(OpenListId, "Reparaciones abiertas", "No hay reparaciones abiertas.", await OpenRepairsAsync())
            ],
            LowStock = await lowStock.Take(ListSize).ToListAsync()
        };
    }

    private async Task<DashboardViewModel> BuildMechanicDashboardAsync(string name)
    {
        var byStatus = await CountByStatusAsync();
        var lowStock = LowStockQuery();
        var repairsUrl = Url.Action("Index", "Repairs");

        return new DashboardViewModel
        {
            Audience = DashboardAudience.Mechanic,
            DisplayName = name,
            Counters =
            [
                new("Pendientes de empezar", byStatus.GetValueOrDefault(RepairStatus.Pending), "fa-clock",
                    DashboardTone.Secondary, repairsUrl),
                new("En progreso", byStatus.GetValueOrDefault(RepairStatus.InProgress), "fa-screwdriver-wrench",
                    DashboardTone.Primary, repairsUrl),
                new("Esperando recambios", byStatus.GetValueOrDefault(RepairStatus.WaitingParts), "fa-hourglass-half",
                    DashboardTone.Warning, repairsUrl),
                new("Recambios con stock bajo", await lowStock.CountAsync(), "fa-triangle-exclamation",
                    DashboardTone.Danger, Url.Action("Index", "SpareParts", new { lowStock = true }))
            ],
            RepairLists =
            [
                new(OpenListId, "Tus reparaciones abiertas", "No tienes reparaciones abiertas.",
                    await OpenRepairsAsync())
            ],
            LowStock = await lowStock.Take(ListSize).ToListAsync()
        };
    }

    /// <summary>Clientes y cuentas sin rol del taller: solo ven lo que es suyo.</summary>
    private async Task<DashboardViewModel> BuildOwnerDashboardAsync(string name)
    {
        var userId = User.GetRequiredUserId();
        var vehicles = await context.Vehicles
            .AsNoTracking()
            .Where(vehicle => vehicle.OwnerId == userId)
            .OrderBy(vehicle => vehicle.LicensePlate)
            .ToListAsync();

        if (vehicles.Count == 0 && !User.IsInRole(RoleNames.Customer))
        {
            return new DashboardViewModel { Audience = DashboardAudience.NewAccount, DisplayName = name };
        }

        var byStatus = await CountByStatusAsync();
        var ready = byStatus.GetValueOrDefault(RepairStatus.Completed);

        var lists = new List<DashboardRepairList>();
        if (ready > 0)
        {
            lists.Add(new(ReadyListId, "Listos para recoger", "", await ReadyRepairsAsync()));
        }

        lists.Add(new(OpenListId, "En el taller", "No tienes ningún vehículo en reparación.",
            await OpenRepairsAsync()));

        return new DashboardViewModel
        {
            Audience = DashboardAudience.Customer,
            DisplayName = name,
            ReadyForPickup = ready,
            Counters =
            [
                new("Mis vehículos", vehicles.Count, "fa-car-side", DashboardTone.Secondary,
                    Url.Action("Index", "Vehicle")),
                new("En el taller", OpenCount(byStatus), "fa-gears", DashboardTone.Primary, $"#{OpenListId}"),
                new("Listos para recoger", ready, "fa-circle-check", DashboardTone.Success,
                    ready > 0 ? $"#{ReadyListId}" : null),
                new("Entregadas", byStatus.GetValueOrDefault(RepairStatus.Delivered), "fa-clipboard-check",
                    DashboardTone.Dark, Url.Action("Index", "Repairs"))
            ],
            RepairLists = lists,
            Vehicles = vehicles
        };
    }

    private IQueryable<Repair> VisibleRepairs() => context.Repairs.AsNoTracking().VisibleTo(User);

    private Task<Dictionary<RepairStatus, int>> CountByStatusAsync() => VisibleRepairs()
        .GroupBy(repair => repair.Status)
        .Select(group => new { Status = group.Key, Count = group.Count() })
        .ToDictionaryAsync(item => item.Status, item => item.Count);

    private static int OpenCount(Dictionary<RepairStatus, int> byStatus) =>
        byStatus.GetValueOrDefault(RepairStatus.Pending) +
        byStatus.GetValueOrDefault(RepairStatus.InProgress) +
        byStatus.GetValueOrDefault(RepairStatus.WaitingParts);

    // Primero lo que lleva más tiempo esperando.
    private Task<List<Repair>> OpenRepairsAsync() => FirstRepairsAsync(VisibleRepairs()
        .Where(repair => repair.Status != RepairStatus.Completed && repair.Status != RepairStatus.Delivered)
        .OrderBy(repair => repair.OpenedAt));

    private Task<List<Repair>> ReadyRepairsAsync() => FirstRepairsAsync(VisibleRepairs()
        .Where(repair => repair.Status == RepairStatus.Completed)
        .OrderBy(repair => repair.CompletedAt));

    private static Task<List<Repair>> FirstRepairsAsync(IQueryable<Repair> repairs) => repairs
        .Include(repair => repair.Vehicle)
        .Include(repair => repair.Mechanic)
        .Take(ListSize)
        .ToListAsync();

    private IQueryable<SparePart> LowStockQuery() => context.SpareParts
        .AsNoTracking()
        .Where(part => part.Stock <= part.MinStock)
        .OrderBy(part => part.Stock - part.MinStock)
        .ThenBy(part => part.Name);

    // La petición fallida puede ser un POST sin token válido: la página de error no lo exige.
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
    });

    /// <summary>Página para las respuestas de error sin contenido; conserva el código de estado.</summary>
    /// <remarks>El código se toma solo de la ruta: la petición fallida puede traer un campo "Id".</remarks>
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult ErrorStatus([FromRoute] int id)
    {
        var code = id is >= 400 and <= 599 ? id : StatusCodes.Status404NotFound;
        Response.StatusCode = code;
        return View(ErrorPageViewModel.ForStatus(code));
    }
}
