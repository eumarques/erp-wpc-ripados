using Microsoft.AspNetCore.Identity;

namespace WpcErp.Infrastructure.Identidade;

public sealed class Usuario : IdentityUser<Guid>
{
    public Usuario() => Id = Guid.CreateVersion7();

    public required string NomeCompleto { get; set; }
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; }
}
