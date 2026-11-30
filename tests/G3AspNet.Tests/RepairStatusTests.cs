using G3AspNet.Models;
using G3AspNet.Models.Enum;
using G3AspNet.Utilities;

namespace G3AspNet.Tests;

/// <summary>Presentación de los estados y cambios de estado permitidos.</summary>
public sealed class RepairStatusTests
{
    public static TheoryData<RepairStatus> AllStatuses => new(Enum.GetValues<RepairStatus>());

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void EveryStatus_HasASpanishLabelAndABadgeClass(RepairStatus status)
    {
        foreach (var forCustomer in new[] { false, true })
        {
            Assert.NotEqual(status.ToString(), status.Label(forCustomer));
            Assert.NotEmpty(status.Label(forCustomer));
            Assert.NotEqual(status.ToString(), status.PluralLabel(forCustomer));
        }

        Assert.Equal($"estado estado-{status}", status.BadgeClass());
    }

    [Theory]
    [InlineData(RepairStatus.Pending, "Pendiente", "Pendiente")]
    [InlineData(RepairStatus.InProgress, "En progreso", "En progreso")]
    [InlineData(RepairStatus.WaitingParts, "Esperando recambios", "Esperando recambios")]
    [InlineData(RepairStatus.Completed, "Lista para entregar", "Lista para recoger")]
    [InlineData(RepairStatus.Delivered, "Entregada", "Entregada")]
    public void Labels_DependOnWhoReadsThem(RepairStatus status, string staff, string customer)
    {
        Assert.Equal(staff, status.Label());
        Assert.Equal(customer, status.Label(forCustomer: true));
    }

    [Fact]
    public void OnlyTheExpectedTransitionsAreAllowed()
    {
        var allowed =
            from source in Enum.GetValues<RepairStatus>()
            from target in Enum.GetValues<RepairStatus>()
            where source.CanMoveTo(target)
            select (source, target);

        Assert.Equal(
            [
                (RepairStatus.Pending, RepairStatus.InProgress),
                (RepairStatus.InProgress, RepairStatus.WaitingParts),
                (RepairStatus.InProgress, RepairStatus.Completed),
                (RepairStatus.WaitingParts, RepairStatus.InProgress),
                (RepairStatus.Completed, RepairStatus.Delivered)
            ],
            allowed);
    }

    [Theory]
    [InlineData(RepairType.Tires, "Dos ruedas delanteras", "Neumáticos")]
    [InlineData(RepairType.Other, "Cambiar el retrovisor", "Cambiar el retrovisor")]
    [InlineData(RepairType.Other, "Sustitución de las bombillas de los faros delanteros",
        "Sustitución de las bombillas de los faro…")]
    [InlineData(RepairType.Other, "   ", "Otro")]
    public void WorkSummary_UsesTheDescriptionForOtherWork(RepairType type, string description, string expected) =>
        Assert.Equal(expected, new Repair { RepairType = type, Description = description }.WorkSummary());
}
