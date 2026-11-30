using G3AspNet.Models.Enum;

namespace G3AspNet.Utilities;

public enum StepState
{
    Done,
    Current,
    Upcoming
}

/// <summary>Pasos del seguimiento que ve el cliente de una reparación sin entregar.</summary>
public static class RepairProgress
{
    public static IReadOnlyList<(RepairStatus Status, StepState State)> Steps(RepairStatus current)
    {
        // «Esperando recambios» es una parada: solo aparece mientras la reparación está en ella.
        RepairStatus[] steps = current == RepairStatus.WaitingParts
            ? [RepairStatus.Pending, RepairStatus.InProgress, RepairStatus.WaitingParts, RepairStatus.Completed]
            : [RepairStatus.Pending, RepairStatus.InProgress, RepairStatus.Completed];

        var position = Array.IndexOf(steps, current);

        return steps
            .Select((status, index) => (status,
                index < position ? StepState.Done : index == position ? StepState.Current : StepState.Upcoming))
            .ToList();
    }
}
