using System.ComponentModel.DataAnnotations;

namespace G3AspNet.Models.Enum;

public enum RepairStatus
{
    [Display(Name = "Pendiente")]
    Pending,
    [Display(Name = "En progreso")] 
    InProgress,
    [Display(Name = "Esperando recambios")]
    WaitingParts,
    [Display(Name = "Lista para entregar")] 
    Completed,
    [Display(Name = "Entregada")] 
    Delivered
}
