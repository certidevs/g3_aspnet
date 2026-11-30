using G3AspNet.Models.Enum;

namespace G3AspNet.Models;

/// <summary>
/// Única tabla de cambios de estado permitidos en una reparación. La usan las acciones del
/// controlador y los botones de las vistas. Quién puede hacer cada cambio lo decide la autorización.
/// </summary>
public static class RepairStatusTransitions
{
    private static readonly IReadOnlyDictionary<RepairStatus, RepairStatus[]> Allowed =
        new Dictionary<RepairStatus, RepairStatus[]>
        {
            [RepairStatus.Pending] = [RepairStatus.InProgress],
            [RepairStatus.InProgress] = [RepairStatus.WaitingParts, RepairStatus.Completed],
            [RepairStatus.WaitingParts] = [RepairStatus.InProgress],
            [RepairStatus.Completed] = [RepairStatus.Delivered],
            [RepairStatus.Delivered] = []
        };

    public static bool CanMoveTo(this RepairStatus from, RepairStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
}
