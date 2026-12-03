using Microsoft.AspNetCore.Identity;

namespace WpcErp.Infrastructure.Identidade;

public sealed class Usuario : IdentityUser<Guid>
{
    public Usuario() => Id = Guid.CreateVersion7();

    public required string NomeCompleto { get; set; }
    public bool Ativo { get; set; } = true;
    /// <summary>Comissão sobre o total das vendas feitas por este usuário (0 a 100%).</summary>
    public decimal ComissaoPercentual { get; set; }
    /// <summary>Senha temporária (criada/redefinida pelo admin): deve ser trocada no próximo acesso.</summary>
    public bool DeveTrocarSenha { get; set; }
    public DateTime CriadoEm { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
}
