using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace G3AspNet.Utilities;

/// <summary>Texto visible de los enumerados, tomado de su atributo <see cref="DisplayAttribute"/>.</summary>
public static class EnumExtensions
{
    public static string DisplayName(this System.Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name
        ?? value.ToString();
}
