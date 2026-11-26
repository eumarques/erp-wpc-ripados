using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Financeiro;

namespace WpcErp.Application.Financeiro;

public sealed record AbrirCaixaRequest(
    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal ValorAbertura,
    [MaxLength(500)] string? Observacao = null);

public sealed record MovimentoCaixaRequest(
    [Range(typeof(decimal), "0.01", "9999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal Valor,
    [Required(ErrorMessage = "Informe o motivo."), MinLength(3), MaxLength(200)] string Descricao);

public sealed record FecharCaixaRequest(
    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal ValorContado,
    [MaxLength(500)] string? Observacao = null);

public sealed record ResumoCaixaDto(
    Guid Id, DateTime AbertoEm, string? AbertoPorNome, decimal ValorAbertura, decimal VendasDinheiro,
    decimal OutrasEntradasDinheiro, decimal Suprimentos, decimal Sangrias, decimal SaidasDinheiro, decimal SaldoEsperado,
    StatusCaixa Status, DateTime? FechadoEm, string? FechadoPorNome, decimal? ValorInformado, decimal? Diferenca, string? Observacao);

/// <summary>
/// Caixa físico (gaveta de dinheiro). Um aberto por vez. Todo dinheiro que entra ou sai — vendas, estornos,
/// quitações, suprimentos e sangrias — fica vinculado ao caixa aberto, permitindo a conferência no fechamento.
/// </summary>
public sealed class ServicoCaixa(IAppDbContext db, IUsuarioAtual usuario, IAuditoria auditoria, TimeProvider relogio)
{
    public Task<Caixa?> AbertoAsync(CancellationToken ct) =>
        db.Caixas.FirstOrDefaultAsync(c => c.Status == StatusCaixa.Aberto, ct);

    /// <summary>Exigido por qualquer movimentação em dinheiro.</summary>
    public async Task<Caixa> ExigirAbertoAsync(CancellationToken ct) =>
        await AbertoAsync(ct) ?? throw new RegraNegocioException("O caixa está fechado. Abra o caixa para movimentar dinheiro.");

    public async Task<ResumoCaixaDto?> ResumoAbertoAsync(CancellationToken ct) =>
        await AbertoAsync(ct) is { } c ? await ResumoAsync(c.Id, ct) : null;

    public async Task<ResumoCaixaDto> AbrirAsync(AbrirCaixaRequest req, CancellationToken ct)
    {
        if (await AbertoAsync(ct) is not null) throw new ConflitoException("Já existe um caixa aberto.");
        var c = new Caixa
        {
            AbertoEm = relogio.GetUtcNow().UtcDateTime, AbertoPorId = UsuarioId(), ValorAbertura = Math.Round(req.ValorAbertura, 2),
            Observacao = string.IsNullOrWhiteSpace(req.Observacao) ? null : req.Observacao.Trim(),
        };
        db.Caixas.Add(c);
        await db.SaveChangesAsync(ct); // índice único garante um aberto mesmo com abertura simultânea
        await auditoria.RegistrarAsync("Caixa.Aberto", nameof(Caixa), c.Id.ToString(), valoresNovos: new { c.ValorAbertura }, ct: ct);
        return await ResumoAsync(c.Id, ct);
    }

    public async Task<ResumoCaixaDto> MovimentarAsync(bool suprimento, MovimentoCaixaRequest req, CancellationToken ct)
    {
        var caixa = await ExigirAbertoAsync(ct);
        if (!suprimento)
        {
            var resumo = await ResumoAsync(caixa.Id, ct);
            if (req.Valor > resumo.SaldoEsperado)
                throw new RegraNegocioException($"Sangria maior que o dinheiro esperado no caixa ({resumo.SaldoEsperado:N2}).");
        }
        db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
        {
            Data = relogio.GetUtcNow().UtcDateTime, Tipo = suprimento ? TipoLancamento.Entrada : TipoLancamento.Saida,
            Origem = suprimento ? OrigemLancamento.Suprimento : OrigemLancamento.Sangria, OrigemId = caixa.Id,
            Descricao = (suprimento ? "Suprimento: " : "Sangria: ") + req.Descricao.Trim(),
            CategoriaFinanceiraId = CategoriasFinanceirasPadrao.TransferenciasCaixa, Valor = Math.Round(req.Valor, 2),
            FormaPagamento = FormaPagamento.Dinheiro, CaixaId = caixa.Id, UsuarioId = UsuarioId(),
        });
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(suprimento ? "Caixa.Suprimento" : "Caixa.Sangria", nameof(Caixa), caixa.Id.ToString(),
            valoresNovos: new { req.Valor, req.Descricao }, ct: ct);
        return await ResumoAsync(caixa.Id, ct);
    }

    public async Task<ResumoCaixaDto> FecharAsync(FecharCaixaRequest req, CancellationToken ct)
    {
        var caixa = await ExigirAbertoAsync(ct);
        var esperado = (await ResumoAsync(caixa.Id, ct)).SaldoEsperado;
        caixa.Fechar(Math.Round(req.ValorContado, 2), esperado, UsuarioId(), relogio.GetUtcNow().UtcDateTime, req.Observacao);
        await db.SaveChangesAsync(ct); // xmin barra fechamento concorrente
        await auditoria.RegistrarAsync("Caixa.Fechado", nameof(Caixa), caixa.Id.ToString(),
            valoresNovos: new { esperado, contado = caixa.ValorInformado, caixa.Diferenca }, ct: ct);
        return await ResumoAsync(caixa.Id, ct);
    }

    public async Task<Pagina<ResumoCaixaDto>> HistoricoAsync(int pagina, int tamanho, CancellationToken ct)
    {
        var ids = await db.Caixas.AsNoTracking().OrderByDescending(c => c.AbertoEm).Select(c => c.Id).PaginarAsync(pagina, tamanho, ct);
        var itens = new List<ResumoCaixaDto>();
        foreach (var id in ids.Itens) itens.Add(await ResumoAsync(id, ct));
        return new Pagina<ResumoCaixaDto>(itens, ids.Total, ids.NumeroPagina, ids.Tamanho);
    }

    public async Task<ResumoCaixaDto> ResumoAsync(Guid id, CancellationToken ct)
    {
        var c = await db.Caixas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Caixa não encontrado.");
        var mov = await db.LancamentosFinanceiros.AsNoTracking()
            .Where(l => l.CaixaId == id && l.FormaPagamento == FormaPagamento.Dinheiro)
            .GroupBy(l => new { l.Origem, l.Tipo })
            .Select(g => new { g.Key.Origem, g.Key.Tipo, Total = g.Sum(l => l.Valor) })
            .ToListAsync(ct);

        decimal Soma(Func<OrigemLancamento, bool> origem, TipoLancamento tipo) =>
            mov.Where(m => origem(m.Origem) && m.Tipo == tipo).Sum(m => m.Total);

        var vendas = Soma(o => o == OrigemLancamento.Venda, TipoLancamento.Entrada);
        var suprimentos = Soma(o => o == OrigemLancamento.Suprimento, TipoLancamento.Entrada);
        var sangrias = Soma(o => o == OrigemLancamento.Sangria, TipoLancamento.Saida);
        var outrasEntradas = Soma(o => o is not (OrigemLancamento.Venda or OrigemLancamento.Suprimento), TipoLancamento.Entrada);
        var saidas = Soma(o => o != OrigemLancamento.Sangria, TipoLancamento.Saida);
        var esperado = c.ValorAbertura + vendas + suprimentos + outrasEntradas - sangrias - saidas;

        var nomes = await db.NomesUsuariosAsync(new[] { c.AbertoPorId }.Concat(c.FechadoPorId is { } f ? [f] : []), ct);
        return new ResumoCaixaDto(c.Id, c.AbertoEm, nomes.GetValueOrDefault(c.AbertoPorId), c.ValorAbertura, vendas, outrasEntradas,
            suprimentos, sangrias, saidas, esperado, c.Status, c.FechadoEm,
            c.FechadoPorId is { } fp ? nomes.GetValueOrDefault(fp) : null, c.ValorInformado, c.Diferenca, c.Observacao);
    }

    private Guid UsuarioId() => usuario.Id ?? throw new InvalidOperationException("Usuário não identificado.");
}
