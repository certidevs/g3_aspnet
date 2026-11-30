using G3AspNet.Models;
using G3AspNet.Models.Enum;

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

/// <summary>Portada de una cuenta con sesión iniciada. Solo se rellena la parte de su perfil.</summary>
public sealed class DashboardViewModel
{
    public required DashboardAudience Audience { get; init; }
    public required string DisplayName { get; init; }
    public AdminDashboard? Admin { get; init; }
    public MechanicDashboard? Mechanic { get; init; }
    public CustomerDashboard? Customer { get; init; }
}

public sealed class AdminDashboard
{
    public int OpenCount { get; init; }
    public int ReadyCount { get; init; }
    public int LowStockCount { get; init; }

    /// <summary>Reparaciones abiertas desde hace más días que el umbral configurado.</summary>
    public int DelayedCount { get; init; }

    public IReadOnlyList<Repair> Ready { get; init; } = [];
    public IReadOnlyList<Repair> Open { get; init; } = [];
    public IReadOnlyList<SparePart> LowStock { get; init; } = [];

    /// <summary>Vehículos con más de una reparación abierta: id del vehículo y cuántas tiene.</summary>
    public IReadOnlyDictionary<int, int> RepeatedVehicles { get; init; } = new Dictionary<int, int>();

    public IReadOnlyList<MechanicLoad> Workload { get; init; } = [];
    public IReadOnlyList<StatusCount> ByStatus { get; init; } = [];
}

/// <summary>Reparaciones abiertas que tiene asignadas un mecánico.</summary>
public sealed record MechanicLoad(string Name, int OpenRepairs);

public sealed record StatusCount(RepairStatus Status, int Count);

public sealed class MechanicDashboard
{
    public int PendingCount { get; init; }
    public int InProgressCount { get; init; }
    public int WaitingCount { get; init; }
    public int LowStockCount { get; init; }

    /// <summary>La reparación pendiente que lleva más tiempo esperando.</summary>
    public Repair? NextJob { get; init; }

    public IReadOnlyList<Repair> Open { get; init; } = [];

    /// <summary>Recambios ya asignados a sus reparaciones abiertas.</summary>
    public IReadOnlyList<AssignedPart> Parts { get; init; } = [];
}

/// <summary>Un recambio usado en reparaciones abiertas y las existencias que quedan.</summary>
public sealed record AssignedPart(SparePart SparePart, int Units, IReadOnlyList<string> Plates);

public sealed class CustomerDashboard
{
    public int OpenCount { get; init; }
    public int ReadyCount { get; init; }
    public int DeliveredCount { get; init; }
    public IReadOnlyList<CustomerVehicle> Vehicles { get; init; } = [];
}

/// <summary>
/// Un vehículo del cliente con las reparaciones que aún no ha recogido o, si no tiene
/// ninguna, la última terminada.
/// </summary>
public sealed record CustomerVehicle(Vehicle Vehicle, IReadOnlyList<Repair> Active, Repair? LastFinished);

/// <summary>Cifra destacada. <paramref name="Tone"/> es el sufijo de una clase <c>tono-*</c>.</summary>
public sealed record SmallBox(string Label, int Value, string Icon, string Tone, string? Url = null);

/// <summary>Tarjeta con una tabla corta de reparaciones.</summary>
public sealed record RepairTable(
    string Id,
    string Title,
    string EmptyMessage,
    IReadOnlyList<Repair> Repairs,
    bool ShowMechanic = true,
    bool ShowStatus = true,
    IReadOnlyDictionary<int, int>? RepeatedVehicles = null);
