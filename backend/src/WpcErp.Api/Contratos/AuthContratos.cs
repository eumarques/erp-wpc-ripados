using System.ComponentModel.DataAnnotations;

namespace WpcErp.Api.Contratos;

public sealed record LoginRequest(
    [Required(ErrorMessage = "Informe o usuário."), MaxLength(100)] string Usuario,
    [Required(ErrorMessage = "Informe a senha."), MaxLength(200)] string Senha);

public sealed record CodigoRequest(
    [Required(ErrorMessage = "Informe o código."), MaxLength(20)] string Codigo);

public sealed record LoginResponse(string Status);

public sealed record SessaoResponse(
    bool Autenticado,
    Guid? Id = null,
    string? Nome = null,
    string? Usuario = null,
    string? Perfil = null,
    IReadOnlyList<string>? Permissoes = null,
    bool DoisFatoresAtivo = false,
    bool ExigeTrocarSenha = false,
    bool ExigeConfigurar2fa = false);

public sealed record AlterarSenhaRequest(
    [Required(ErrorMessage = "Informe a senha atual.")] string SenhaAtual,
    [Required(ErrorMessage = "Informe a nova senha."), MinLength(10, ErrorMessage = "A senha deve ter pelo menos 10 caracteres."), MaxLength(200)] string NovaSenha);

public sealed record Configuracao2faResponse(bool Ativo, string? Chave, string? UriAutenticador);

public sealed record CodigosRecuperacaoResponse(IReadOnlyList<string> CodigosRecuperacao);
