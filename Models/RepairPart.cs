using System.ComponentModel.DataAnnotations;


namespace G3AspNet.Models;

public class RepairPart
{
    /// <summary>Unidades máximas de un recambio en una línea.</summary>
    public const int MaxQuantity = 1000;

    public int Id { get; set; }
    public int RepairId { get; set; }
    public int SparePartId { get; set; }
    [Range(1, MaxQuantity)] 
    public int Quantity { get; set; }
    [Range(0, 100000)] 
    public decimal UnitPrice { get; set; }

    // Navegaciones asociadas a RepairId y SparePartId; se deben cargar para usarlas.
    public Repair Repair { get; set; } = null!;
    public SparePart SparePart { get; set; } = null!;
}
