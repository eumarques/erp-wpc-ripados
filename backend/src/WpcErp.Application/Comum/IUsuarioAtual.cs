namespace WpcErp.Application.Comum;

/// <summary>Usuário autenticado na requisição atual (implementado na API).</summary>
public interface IUsuarioAtual
{
    Guid? Id { get; }
    string? Nome { get; }
    string? Ip { get; }
}

/// <summary>Registro de ações sensíveis em LogsAuditoria. Nunca passar senhas, tokens ou códigos.</summary>
public interface IAuditoria
{
    Task RegistrarAsync(string acao, string entidade, string? entidadeId,
        object? valoresAnteriores = null, object? valoresNovos = null, CancellationToken ct = default);
}
