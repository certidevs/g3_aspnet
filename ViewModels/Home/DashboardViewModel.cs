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
    public int ActiveAccounts { get; init; }
    public IReadOnlyList<Repair> Ready { get; init; } = [];
    public IReadOnlyList<Repair> Open { get; init; } = [];
    public IReadOnlyList<SparePart> LowStock { get; init; } = [];
}

public sealed class MechanicDashboard
{
    public int PendingCount { get; init; }
    public int InProgressCount { get; init; }
    public int WaitingCount { get; init; }
    public int LowStockCount { get; init; }
    public IReadOnlyList<Repair> Open { get; init; } = [];
    public IReadOnlyList<SparePart> LowStock { get; init; } = [];
}

public sealed class CustomerDashboard
{
    public int OpenCount { get; init; }
    public int ReadyCount { get; init; }
    public int DeliveredCount { get; init; }
    public IReadOnlyList<Repair> Ready { get; init; } = [];
    public IReadOnlyList<Repair> Open { get; init; } = [];
    public IReadOnlyList<Vehicle> Vehicles { get; init; } = [];
}

/// <summary>Cifra destacada. <paramref name="Tone"/> es el sufijo de una clase <c>tono-*</c>.</summary>
public sealed record SmallBox(string Label, int Value, string Icon, string Tone, string? Url = null);

/// <summary>Tarjeta con una tabla corta de reparaciones.</summary>
public sealed record RepairTable(
    string Id,
    string Title,
    string EmptyMessage,
    IReadOnlyList<Repair> Repairs,
    bool ShowMechanic = true,
    bool ShowStatus = true);
