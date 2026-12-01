using System.Security.Claims;
using G3AspNet.Models;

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
}
