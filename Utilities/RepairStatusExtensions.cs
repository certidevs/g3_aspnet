using G3AspNet.Models.Enum;

namespace G3AspNet.Utilities;

/// <summary>Única fuente del texto y el color con que se presenta cada estado de una reparación.</summary>
public static class RepairStatusExtensions
{
    /// <summary>
    /// Nombre del estado. El cliente lee «Lista para recoger» donde el taller lee «Lista para entregar».
    /// </summary>
    public static string Label(this RepairStatus status, bool forCustomer = false) =>
        forCustomer && status == RepairStatus.Completed ? "Lista para recoger" : status.DisplayName();

    /// <summary>Nombre del estado cuando se cuentan varias reparaciones.</summary>
    public static string PluralLabel(this RepairStatus status, bool forCustomer = false) => status switch
    {
        RepairStatus.Pending => "Pendientes",
        RepairStatus.Completed => forCustomer ? "Listas para recoger" : "Listas para entregar",
        RepairStatus.Delivered => "Entregadas",
        // «En progreso» y «Esperando recambios» no cambian en plural.
        _ => status.Label(forCustomer)
    };

    /// <summary>Clases CSS de la etiqueta; el color de cada estado está en <c>site.css</c>.</summary>
    public static string BadgeClass(this RepairStatus status) => $"estado estado-{status}";
}
