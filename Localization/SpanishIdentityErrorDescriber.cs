using Microsoft.AspNetCore.Identity;

namespace G3AspNet.Localization;

/// <summary>
/// Avisos de ASP.NET Core Identity en español. Se conservan los códigos originales,
/// que son los que permiten distinguir cada error desde el código.
/// </summary>
public sealed class SpanishIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) =>
        new() { Code = code, Description = description };

    public override IdentityError DefaultError() =>
        Error(nameof(DefaultError), "Se ha producido un error. Inténtalo de nuevo.");

    public override IdentityError ConcurrencyFailure() =>
        Error(nameof(ConcurrencyFailure),
            "Otra persona ha modificado la cuenta mientras guardabas. Revisa los datos y vuelve a intentarlo.");

    public override IdentityError PasswordMismatch() =>
        Error(nameof(PasswordMismatch), "La contraseña actual no es correcta.");

    public override IdentityError InvalidToken() =>
        Error(nameof(InvalidToken), "El código o enlace de verificación no es válido o ha caducado.");

    public override IdentityError RecoveryCodeRedemptionFailed() =>
        Error(nameof(RecoveryCodeRedemptionFailed), "El código de recuperación no es válido.");

    public override IdentityError LoginAlreadyAssociated() =>
        Error(nameof(LoginAlreadyAssociated), "Ese inicio de sesión externo ya está asociado a una cuenta.");

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName),
            $"El usuario «{userName}» no es válido: solo puede contener letras sin tildes, números y los símbolos - . _ @ +");

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), $"El email «{email}» no es válido.");

    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), $"El usuario «{userName}» ya está en uso.");

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), $"El email «{email}» ya está en uso.");

    public override IdentityError InvalidRoleName(string? role) =>
        Error(nameof(InvalidRoleName), $"El nombre de rol «{role}» no es válido.");

    public override IdentityError DuplicateRoleName(string role) =>
        Error(nameof(DuplicateRoleName), $"El rol «{role}» ya existe.");

    public override IdentityError UserAlreadyHasPassword() =>
        Error(nameof(UserAlreadyHasPassword), "La cuenta ya tiene una contraseña.");

    public override IdentityError UserLockoutNotEnabled() =>
        Error(nameof(UserLockoutNotEnabled), "El bloqueo no está activado para esta cuenta.");

    public override IdentityError UserAlreadyInRole(string role) =>
        Error(nameof(UserAlreadyInRole), $"La cuenta ya tiene el rol «{role}».");

    public override IdentityError UserNotInRole(string role) =>
        Error(nameof(UserNotInRole), $"La cuenta no tiene el rol «{role}».");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars),
            $"La contraseña debe usar al menos {uniqueChars} caracteres distintos.");

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe incluir al menos un símbolo.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "La contraseña debe incluir al menos un número.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "La contraseña debe incluir al menos una letra minúscula.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "La contraseña debe incluir al menos una letra mayúscula.");
}
