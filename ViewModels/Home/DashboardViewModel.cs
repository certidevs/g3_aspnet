using G3AspNet.Models;

namespace G3AspNet.ViewModels.Home;

/// <summary>Quién mira la portada: decide qué información se le presenta.</summary>
public enum DashboardAudience
{
    Admin,
    Mechanic,
    Customer,

    /// <summary>Cuenta sin rol del taller y sin vehículos, como la recién registrada.</summary>
    NewAccount
}

/// <summary>Color de una caja de cifra; cada uno corresponde a una clase <c>dash-*</c> del CSS.</summary>
public enum DashboardTone
{
    Primary,
    Success,
    Warning,
    Danger,
    Secondary,
    Dark
}

/// <summary>Cifra destacada. <paramref name="Url"/> es opcional.</summary>
public sealed record DashboardCounter(
    string Label, int Value, string Icon, DashboardTone Tone, string? Url = null);

/// <summary>Tabla de reparaciones con las primeras filas de un grupo.</summary>
public sealed record DashboardRepairList(
    string Id, string Title, string EmptyMessage, IReadOnlyList<Repair> Repairs);

/// <summary>Portada de una cuenta con sesión iniciada.</summary>
public sealed class DashboardViewModel
{
    public required DashboardAudience Audience { get; init; }
    public required string DisplayName { get; init; }
    public IReadOnlyList<DashboardCounter> Counters { get; init; } = [];
    public IReadOnlyList<DashboardRepairList> RepairLists { get; init; } = [];

    /// <summary>Recambios con stock bajo; solo se rellena para el personal del taller.</summary>
    public IReadOnlyList<SparePart> LowStock { get; init; } = [];

    /// <summary>Vehículos propios; solo se rellena para clientes.</summary>
    public IReadOnlyList<Vehicle> Vehicles { get; init; } = [];

    /// <summary>Reparaciones terminadas que el cliente todavía no ha recogido.</summary>
    public int ReadyForPickup { get; init; }

    public bool IsStaff => Audience is DashboardAudience.Admin or DashboardAudience.Mechanic;
}
