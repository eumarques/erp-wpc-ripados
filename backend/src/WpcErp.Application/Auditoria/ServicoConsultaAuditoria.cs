using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;

namespace WpcErp.Application.Auditoria;

public sealed record LogAuditoriaDto(long Id, DateTime Data, string? UsuarioNome, string Acao, string Entidade, string? EntidadeId,
    string? ValoresAnteriores, string? ValoresNovos, string? Ip);

public sealed record FiltroAuditoria(DateOnly? De = null, DateOnly? Ate = null, string? Acao = null, string? Usuario = null,
    string? Entidade = null, int Pagina = 1, int Tamanho = 50);

/// <summary>Consulta somente leitura dos registros de auditoria (imutáveis no banco).</summary>
public sealed class ServicoConsultaAuditoria(IAppDbContext db)
{
    public async Task<Pagina<LogAuditoriaDto>> ListarAsync(FiltroAuditoria f, CancellationToken ct)
    {
        var q = db.LogsAuditoria.AsNoTracking().AsQueryable();
        if (f.De is { } de) { var ini = FusoHorario.InicioDoDiaUtc(de); q = q.Where(l => l.Data >= ini); }
        if (f.Ate is { } ate) { var fim = FusoHorario.FimDoDiaUtc(ate); q = q.Where(l => l.Data < fim); }
        if (!string.IsNullOrWhiteSpace(f.Acao))
        {
            var p = Consultas.PadraoContem(f.Acao);
            q = q.Where(l => EF.Functions.Like(l.Acao.ToLower(), p, @"\"));
        }
        if (!string.IsNullOrWhiteSpace(f.Usuario))
        {
            var p = Consultas.PadraoContem(f.Usuario);
            q = q.Where(l => l.UsuarioNome != null && EF.Functions.Like(l.UsuarioNome.ToLower(), p, @"\"));
        }
        if (!string.IsNullOrWhiteSpace(f.Entidade)) q = q.Where(l => l.Entidade == f.Entidade);

        return await q.OrderByDescending(l => l.Id)
            .Select(l => new LogAuditoriaDto(l.Id, l.Data, l.UsuarioNome, l.Acao, l.Entidade, l.EntidadeId, l.ValoresAnteriores, l.ValoresNovos, l.Ip))
            .PaginarAsync(f.Pagina, f.Tamanho, ct);
    }

    public async Task<IReadOnlyList<string>> EntidadesAsync(CancellationToken ct) =>
        await db.LogsAuditoria.AsNoTracking().Select(l => l.Entidade).Distinct().OrderBy(e => e).ToListAsync(ct);
}
