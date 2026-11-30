namespace G3AspNet.Services;

/// <summary>Ajustes de la página de inicio. Se leen de la sección <c>Dashboard</c>.</summary>
public sealed class DashboardOptions
{
    /// <summary>Días que puede llevar abierta una reparación antes de considerarse retrasada.</summary>
    public int DiasRetraso { get; set; } = 5;
}
