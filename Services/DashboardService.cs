using System.Security.Claims;
using G3AspNet.Data;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using G3AspNet.Utilities;
using G3AspNet.ViewModels.Home;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace G3AspNet.Services;

/// <summary>
/// Consultas de la página de inicio. Todo lo relativo a reparaciones pasa por
/// <see cref="RepairQueryExtensions.VisibleTo"/>: cada perfil ve solo lo que puede consultar.
/// </summary>
public sealed class DashboardService(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager,
    WorkshopClock clock)
{
    public const int ListSize = 5;

    public async Task<DashboardViewModel> BuildAsync(ClaimsPrincipal principal)
    {
        var user = await userManager.GetUserAsync(principal);
        var name = user?.DisplayName ?? user?.UserName ?? "";

        // Misma precedencia que la visibilidad de las reparaciones: Admin, Mechanic y el resto.
        if (principal.IsInRole(RoleNames.Admin))
        {
            return new() { Audience = DashboardAudience.Admin, DisplayName = name, Admin = await AdminAsync(principal) };
        }

        if (principal.IsInRole(RoleNames.Mechanic))
        {
            return new()
            {
                Audience = DashboardAudience.Mechanic,
                DisplayName = name,
                Mechanic = await MechanicAsync(principal)
            };
        }

        return await OwnerAsync(principal, name);
    }

    private async Task<AdminDashboard> AdminAsync(ClaimsPrincipal principal)
    {
        var byStatus = await CountByStatusAsync(principal);
        var lowStock = LowStockQuery();

        var delayedBefore = clock.DelayCutoffUtc();

        return new AdminDashboard
        {
            OpenCount = OpenCount(byStatus),
            ReadyCount = byStatus.GetValueOrDefault(RepairStatus.Completed),
            LowStockCount = await lowStock.CountAsync(),
            DelayedCount = await OpenQuery(principal).CountAsync(repair => repair.OpenedAt < delayedBefore),
            // Con el propietario: la tabla de entregas ofrece avisarle.
            Ready = await FirstRepairsAsync(ReadyQuery(principal).Include(repair => repair.Vehicle.Owner)),
            Open = await OpenRepairsAsync(principal),
            LowStock = await lowStock.Take(ListSize).ToListAsync(),
            RepeatedVehicles = await OpenQuery(principal)
                .GroupBy(repair => repair.VehicleId)
                .Where(group => group.Count() > 1)
                .Select(group => new { VehicleId = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.VehicleId, item => item.Count),
            Workload = await WorkloadAsync(principal),
            ByStatus = System.Enum.GetValues<RepairStatus>()
                .Select(status => new StatusCount(status, byStatus.GetValueOrDefault(status)))
                .ToList()
        };
    }

    /// <summary>Todos los mecánicos activos, también los libres, y cualquiera que tenga trabajo abierto.</summary>
    private async Task<List<MechanicLoad>> WorkloadAsync(ClaimsPrincipal principal)
    {
        var open = await OpenQuery(principal)
            .GroupBy(repair => repair.MechanicId)
            .Select(group => new { MechanicId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.MechanicId, item => item.Count);

        var mechanics = await userManager.GetUsersInRoleAsync(RoleNames.Mechanic);

        return mechanics
            .Where(mechanic => mechanic.IsActive || open.ContainsKey(mechanic.Id))
            .Select(mechanic => new MechanicLoad(
                mechanic.DisplayName ?? mechanic.UserName ?? "", open.GetValueOrDefault(mechanic.Id)))
            .OrderByDescending(load => load.OpenRepairs)
            .ThenBy(load => load.Name)
            .ToList();
    }

    private async Task<MechanicDashboard> MechanicAsync(ClaimsPrincipal principal)
    {
        var byStatus = await CountByStatusAsync(principal);

        return new MechanicDashboard
        {
            PendingCount = byStatus.GetValueOrDefault(RepairStatus.Pending),
            InProgressCount = byStatus.GetValueOrDefault(RepairStatus.InProgress),
            WaitingCount = byStatus.GetValueOrDefault(RepairStatus.WaitingParts),
            LowStockCount = await LowStockQuery().CountAsync(),
            NextJob = await OpenQuery(principal)
                .Where(repair => repair.Status == RepairStatus.Pending)
                .OrderBy(repair => repair.OpenedAt)
                .Include(repair => repair.Vehicle)
                .FirstOrDefaultAsync(),
            Open = await OpenRepairsAsync(principal),
            Parts = await AssignedPartsAsync(principal)
        };
    }

    private async Task<List<AssignedPart>> AssignedPartsAsync(ClaimsPrincipal principal)
    {
        var openIds = OpenQuery(principal).Select(repair => repair.Id);
        var lines = await context.RepairParts
            .AsNoTracking()
            .Where(line => openIds.Contains(line.RepairId))
            .Include(line => line.SparePart)
            .Include(line => line.Repair.Vehicle)
            .ToListAsync();

        // Primero los que están por debajo del mínimo.
        return lines
            .GroupBy(line => line.SparePartId)
            .Select(group => new AssignedPart(
                group.First().SparePart,
                group.Sum(line => line.Quantity),
                group.Select(line => line.Repair.Vehicle.LicensePlate).Distinct().Order().ToList()))
            .OrderByDescending(part => part.SparePart.IsLowStock)
            .ThenBy(part => part.SparePart.Name)
            .ToList();
    }

    /// <summary>Clientes y cuentas sin rol del taller: solo ven lo que es suyo.</summary>
    private async Task<DashboardViewModel> OwnerAsync(ClaimsPrincipal principal, string name)
    {
        var userId = principal.GetRequiredUserId();
        var vehicles = await context.Vehicles
            .AsNoTracking()
            .Where(vehicle => vehicle.OwnerId == userId)
            .OrderBy(vehicle => vehicle.LicensePlate)
            .ToListAsync();

        // Sin vehículos no hay nada que seguir, tenga o no el rol de cliente.
        if (vehicles.Count == 0)
        {
            return new() { Audience = DashboardAudience.NewAccount, DisplayName = name };
        }

        var repairs = await VisibleRepairs(principal).ToListAsync();
        var byVehicle = repairs.ToLookup(repair => repair.VehicleId);

        return new()
        {
            Audience = DashboardAudience.Customer,
            DisplayName = name,
            Customer = new CustomerDashboard
            {
                OpenCount = repairs.Count(repair => !repair.IsClosed),
                ReadyCount = repairs.Count(repair => repair.Status == RepairStatus.Completed),
                DeliveredCount = repairs.Count(repair => repair.Status == RepairStatus.Delivered),
                Vehicles = vehicles.Select(vehicle => ToCustomerVehicle(vehicle, byVehicle[vehicle.Id])).ToList()
            }
        };
    }

    private static CustomerVehicle ToCustomerVehicle(Vehicle vehicle, IEnumerable<Repair> repairs)
    {
        var all = repairs.ToList();

        // Primero lo que ya se puede recoger y después lo más antiguo.
        var active = all
            .Where(repair => repair.Status != RepairStatus.Delivered)
            .OrderByDescending(repair => repair.Status == RepairStatus.Completed)
            .ThenBy(repair => repair.OpenedAt)
            .ToList();

        var lastFinished = active.Count > 0
            ? null
            : all.OrderByDescending(repair => repair.CompletedAt ?? repair.OpenedAt).FirstOrDefault();

        return new CustomerVehicle(vehicle, active, lastFinished);
    }

    private IQueryable<Repair> VisibleRepairs(ClaimsPrincipal principal) =>
        context.Repairs.AsNoTracking().VisibleTo(principal);

    private Task<Dictionary<RepairStatus, int>> CountByStatusAsync(ClaimsPrincipal principal) =>
        VisibleRepairs(principal)
            .GroupBy(repair => repair.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Status, item => item.Count);

    private static int OpenCount(Dictionary<RepairStatus, int> byStatus) =>
        byStatus.GetValueOrDefault(RepairStatus.Pending) +
        byStatus.GetValueOrDefault(RepairStatus.InProgress) +
        byStatus.GetValueOrDefault(RepairStatus.WaitingParts);

    private IQueryable<Repair> OpenQuery(ClaimsPrincipal principal) => VisibleRepairs(principal)
        .Where(repair => repair.Status != RepairStatus.Completed && repair.Status != RepairStatus.Delivered);

    // Primero lo que lleva más tiempo esperando.
    private IQueryable<Repair> ReadyQuery(ClaimsPrincipal principal) => VisibleRepairs(principal)
        .Where(repair => repair.Status == RepairStatus.Completed)
        .OrderBy(repair => repair.CompletedAt);

    private Task<List<Repair>> OpenRepairsAsync(ClaimsPrincipal principal) =>
        FirstRepairsAsync(OpenQuery(principal).OrderBy(repair => repair.OpenedAt));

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
}
