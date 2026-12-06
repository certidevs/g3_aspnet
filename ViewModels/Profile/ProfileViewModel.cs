using G3AspNet.Models;

namespace G3AspNet.ViewModels.Profile;

/// <summary>Datos de la página de perfil y detalle administrativo de usuario.</summary>
public sealed class ProfileViewModel
{
    public ApplicationUser User { get; init; } = null!;
    public string Role { get; init; } = RoleNames.User;
}
