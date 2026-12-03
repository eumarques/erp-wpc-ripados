using System.ComponentModel.DataAnnotations;

namespace WpcErp.Api.Contratos;

public sealed record UsuarioResponse(
    Guid Id, string NomeCompleto, string Usuario, string? Email, string Perfil, bool Ativo,
    bool DoisFatoresAtivo, DateTimeOffset? BloqueadoAte, DateTime? UltimoAcessoEm, IReadOnlyList<string> Permissoes,
    decimal ComissaoPercentual);

public sealed record CriarUsuarioRequest(
    [Required(ErrorMessage = "Informe o nome."), MaxLength(150)] string NomeCompleto,
    [Required(ErrorMessage = "Informe o usuário."), MaxLength(100),
        RegularExpression(@"^[a-zA-Z0-9._\-@]+$", ErrorMessage = "Usuário: apenas letras, números e . _ - @")] string Usuario,
    [EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(150)] string? Email,
    [Required(ErrorMessage = "Informe o perfil.")] string Perfil,
    [Required(ErrorMessage = "Informe a senha temporária."), MaxLength(200)] string SenhaTemporaria,
    IReadOnlyList<string>? Permissoes,
    [Range(typeof(decimal), "0", "100", ErrorMessage = "Comissão: informe de 0 a 100%.")] decimal ComissaoPercentual = 0);

public sealed record AtualizarUsuarioRequest(
    [Required(ErrorMessage = "Informe o nome."), MaxLength(150)] string NomeCompleto,
    [EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(150)] string? Email,
    [Required(ErrorMessage = "Informe o perfil.")] string Perfil,
    bool Ativo,
    IReadOnlyList<string>? Permissoes,
    [Range(typeof(decimal), "0", "100", ErrorMessage = "Comissão: informe de 0 a 100%.")] decimal ComissaoPercentual = 0);

public sealed record RedefinirSenhaRequest(
    [Required(ErrorMessage = "Informe a senha temporária."), MaxLength(200)] string SenhaTemporaria);
