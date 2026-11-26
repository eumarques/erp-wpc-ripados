using System.Text.Json;
using WpcErp.Application.Comum;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.Infrastructure.Auditoria;

internal sealed class ServicoAuditoria(AppDbContext db, IUsuarioAtual usuario, TimeProvider relogio) : IAuditoria
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task RegistrarAsync(string acao, string entidade, string? entidadeId,
        object? valoresAnteriores = null, object? valoresNovos = null, CancellationToken ct = default)
    {
        db.LogsAuditoria.Add(new LogAuditoria
        {
            Data = relogio.GetUtcNow().UtcDateTime,
            UsuarioId = usuario.Id,
            UsuarioNome = usuario.Nome,
            Acao = acao,
            Entidade = entidade,
            EntidadeId = entidadeId,
            ValoresAnteriores = valoresAnteriores is null ? null : JsonSerializer.Serialize(valoresAnteriores, Json),
            ValoresNovos = valoresNovos is null ? null : JsonSerializer.Serialize(valoresNovos, Json),
            Ip = usuario.Ip,
        });
        await db.SaveChangesAsync(ct);
    }
}
