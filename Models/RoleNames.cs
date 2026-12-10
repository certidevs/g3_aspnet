namespace G3AspNet.Models;

/// <summary>Roles de la aplicación y sus etiquetas visibles en español.</summary>
public static class RoleNames
{
    public const string Admin = "Admin";
    public const string User = "User";
    public const string Customer = "Customer";
    public const string Mechanic = "Mechanic";

    public static string DisplayName(string? role) => role switch
    {
        Admin => "Administrador",
        Mechanic => "Mecánico",
        Customer => "Cliente",
        User => "Usuario",
        _ => string.IsNullOrWhiteSpace(role) ? "Usuario" : role
    };
}
