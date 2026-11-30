using G3AspNet.Models;
using G3AspNet.Models.Enum;

namespace G3AspNet.Utilities;

/// <summary>Textos derivados de una reparación.</summary>
public static class RepairExtensions
{
    public const int SummaryLength = 40;

    /// <summary>Nombre del trabajo; si es «Otro», el principio de la descripción, que informa más.</summary>
    public static string WorkSummary(this Repair repair)
    {
        var description = repair.Description.Trim();
        if (repair.RepairType != RepairType.Other || description.Length == 0)
        {
            return repair.RepairType.DisplayName();
        }

        return description.Length <= SummaryLength
            ? description
            : $"{description[..SummaryLength].TrimEnd()}…";
    }
}
