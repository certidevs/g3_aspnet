using System.Security.Claims;
using G3AspNet.Models;
using G3AspNet.Models.Enum;

namespace G3AspNet.Utilities;

/// <summary>Consultas de reparaciones compartidas por varios controladores.</summary>
public static class RepairQueryExtensions
{
    /// <summary>
    /// Limita la consulta a lo que puede ver la cuenta: Admin ve todas, Mechanic las que tiene
    /// asignadas y el resto las de sus propios vehículos.
    /// </summary>
    public static IQueryable<Repair> VisibleTo(this IQueryable<Repair> repairs, ClaimsPrincipal user)
    {
        if (user.IsInRole(RoleNames.Admin))
        {
            return repairs;
        }

        var userId = user.GetRequiredUserId();
        if (user.IsInRole(RoleNames.Mechanic))
        {
            return repairs.Where(repair => repair.MechanicId == userId);
        }

        return repairs.Where(repair => repair.Vehicle.OwnerId == userId);
    }

    /// <summary>Reparaciones sin terminar: ni listas para entregar ni entregadas.</summary>
    public static IQueryable<Repair> OnlyOpen(this IQueryable<Repair> repairs) => repairs
        .Where(repair => repair.Status != RepairStatus.Completed && repair.Status != RepairStatus.Delivered);
}
