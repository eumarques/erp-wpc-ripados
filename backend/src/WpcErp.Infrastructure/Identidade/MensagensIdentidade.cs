using Microsoft.AspNetCore.Identity;

namespace WpcErp.Infrastructure.Identidade;

/// <summary>Mensagens do Identity em português.</summary>
internal sealed class MensagensIdentidade : IdentityErrorDescriber
{
    private static IdentityError E(string code, string msg) => new() { Code = code, Description = msg };

    public override IdentityError DefaultError() => E(nameof(DefaultError), "Ocorreu um erro desconhecido.");
    public override IdentityError ConcurrencyFailure() => E(nameof(ConcurrencyFailure), "O registro foi alterado por outro usuário. Recarregue e tente novamente.");
    public override IdentityError PasswordMismatch() => E(nameof(PasswordMismatch), "Senha incorreta.");
    public override IdentityError InvalidToken() => E(nameof(InvalidToken), "Código inválido ou expirado.");
    public override IdentityError InvalidUserName(string? userName) => E(nameof(InvalidUserName), "Nome de usuário inválido. Use apenas letras, números e . _ - @");
    public override IdentityError InvalidEmail(string? email) => E(nameof(InvalidEmail), "E-mail inválido.");
    public override IdentityError DuplicateUserName(string userName) => E(nameof(DuplicateUserName), "Este nome de usuário já está em uso.");
    public override IdentityError DuplicateEmail(string email) => E(nameof(DuplicateEmail), "Este e-mail já está em uso.");
    public override IdentityError PasswordTooShort(int length) => E(nameof(PasswordTooShort), $"A senha deve ter pelo menos {length} caracteres.");
    public override IdentityError PasswordRequiresDigit() => E(nameof(PasswordRequiresDigit), "A senha deve conter ao menos um número.");
    public override IdentityError PasswordRequiresLower() => E(nameof(PasswordRequiresLower), "A senha deve conter ao menos uma letra minúscula.");
    public override IdentityError PasswordRequiresUpper() => E(nameof(PasswordRequiresUpper), "A senha deve conter ao menos uma letra maiúscula.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => E(nameof(PasswordRequiresNonAlphanumeric), "A senha deve conter ao menos um símbolo.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => E(nameof(PasswordRequiresUniqueChars), $"A senha deve ter ao menos {uniqueChars} caracteres diferentes.");
    public override IdentityError UserAlreadyInRole(string role) => E(nameof(UserAlreadyInRole), $"O usuário já possui o perfil {role}.");
    public override IdentityError UserNotInRole(string role) => E(nameof(UserNotInRole), $"O usuário não possui o perfil {role}.");
    public override IdentityError UserLockoutNotEnabled() => E(nameof(UserLockoutNotEnabled), "Bloqueio não habilitado para este usuário.");
}
