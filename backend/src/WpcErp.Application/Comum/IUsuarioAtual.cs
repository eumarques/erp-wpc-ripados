namespace WpcErp.Application.Comum;

/// <summary>Usuário autenticado na requisição atual (implementado na API).</summary>
public interface IUsuarioAtual
{
    Guid? Id { get; }
    string? Nome { get; }
}
