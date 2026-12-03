using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Financeiro;

public sealed record CategoriaFinanceiraDto(Guid Id, string Nome, TipoCategoriaFinanceira Tipo, bool Ativo, bool Sistema);

public sealed record NovaCategoriaRequest(
    [Required(ErrorMessage = "Informe o nome."), MaxLength(100)] string Nome, TipoCategoriaFinanceira Tipo);

public sealed record LancamentoDto(Guid Id, DateTime Data, TipoLancamento Tipo, OrigemLancamento Origem, string Descricao,
    string CategoriaNome, decimal Valor, FormaPagamento? FormaPagamento, string? UsuarioNome, Guid UsuarioId);

public sealed record NovoLancamentoRequest(
    TipoLancamento Tipo, Guid CategoriaFinanceiraId,
    [Range(typeof(decimal), "0.01", "99999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal Valor,
    [Required(ErrorMessage = "Informe a descrição."), MaxLength(200)] string Descricao,
    FormaPagamento Forma = FormaPagamento.Pix,
    DateOnly? Data = null);

public sealed record FiltroLancamentos(DateOnly? De = null, DateOnly? Ate = null, TipoLancamento? Tipo = null,
    Guid? CategoriaId = null, OrigemLancamento? Origem = null, FormaPagamento? Forma = null, int Pagina = 1, int Tamanho = 50);

public sealed record FluxoCaixaDto(Pagina<LancamentoDto> Pagina, decimal Entradas, decimal Saidas, decimal Saldo);

public sealed record LinhaResultado(string Descricao, decimal Valor);

/// <summary>Demonstrativo de resultado (DRE simplificado) do período.</summary>
public sealed record ResultadoDto(
    DateOnly De, DateOnly Ate, int QuantidadeVendas, decimal ReceitaBruta, decimal Descontos, decimal ReceitaLiquida, decimal Cmv,
    decimal LucroBruto, decimal MargemBruta, decimal TaxasCartao, decimal DespesasOperacionais, IReadOnlyList<LinhaResultado> Despesas,
    decimal OutrasReceitas, IReadOnlyList<LinhaResultado> Receitas, decimal LucroLiquido, decimal MargemLiquida,
    decimal EntradasCaixa, decimal SaidasCaixa);

public sealed class ServicoLancamentos(IAppDbContext db, ServicoCaixa caixas, IUsuarioAtual usuario, IAuditoria auditoria, TimeProvider relogio)
{
    private static readonly Guid[] CategoriasSistema =
    [
        CategoriasFinanceirasPadrao.Vendas, CategoriasFinanceirasPadrao.TaxasCartao, CategoriasFinanceirasPadrao.ComprasMercadorias,
        CategoriasFinanceirasPadrao.TransferenciasCaixa,
    ];

    /// <summary>Origens contabilizadas pelas próprias vendas (receita/CMV/taxas vêm das vendas, não do caixa).</summary>
    private static readonly OrigemLancamento[] OrigensDeVenda =
        [OrigemLancamento.Venda, OrigemLancamento.CancelamentoVenda, OrigemLancamento.TaxaCartao, OrigemLancamento.Suprimento, OrigemLancamento.Sangria];

    public async Task<IReadOnlyList<CategoriaFinanceiraDto>> CategoriasAsync(CancellationToken ct) =>
        (await db.CategoriasFinanceiras.AsNoTracking().OrderBy(c => c.Tipo).ThenBy(c => c.Nome).ToListAsync(ct))
        .Select(c => new CategoriaFinanceiraDto(c.Id, c.Nome, c.Tipo, c.Ativo, CategoriasSistema.Contains(c.Id))).ToList();

    public async Task<CategoriaFinanceiraDto> CriarCategoriaAsync(NovaCategoriaRequest req, CancellationToken ct)
    {
        if (req.Tipo == TipoCategoriaFinanceira.Transferencia) throw new RegraNegocioException("Use receita ou despesa.");
        var nome = req.Nome.Trim();
        if (await db.CategoriasFinanceiras.AnyAsync(c => c.Tipo == req.Tipo && c.Nome.ToLower() == nome.ToLower(), ct))
            throw new ConflitoException($"Já existe a categoria \"{nome}\".");
        var c = new CategoriaFinanceira { Nome = nome, Tipo = req.Tipo };
        db.CategoriasFinanceiras.Add(c);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("CategoriaFinanceira.Criada", nameof(CategoriaFinanceira), c.Id.ToString(), valoresNovos: new { c.Nome, c.Tipo }, ct: ct);
        return new CategoriaFinanceiraDto(c.Id, c.Nome, c.Tipo, c.Ativo, false);
    }

    public async Task<FluxoCaixaDto> ListarAsync(FiltroLancamentos f, CancellationToken ct)
    {
        var q = db.LancamentosFinanceiros.AsNoTracking().AsQueryable();
        if (f.De is { } de) { var ini = FusoHorario.InicioDoDiaUtc(de); q = q.Where(l => l.Data >= ini); }
        if (f.Ate is { } ate) { var fim = FusoHorario.FimDoDiaUtc(ate); q = q.Where(l => l.Data < fim); }
        if (f.Tipo is { } t) q = q.Where(l => l.Tipo == t);
        if (f.CategoriaId is { } c) q = q.Where(l => l.CategoriaFinanceiraId == c);
        if (f.Origem is { } o) q = q.Where(l => l.Origem == o);
        if (f.Forma is { } fp) q = q.Where(l => l.FormaPagamento == fp);

        var entradas = await q.Where(l => l.Tipo == TipoLancamento.Entrada).SumAsync(l => l.Valor, ct);
        var saidas = await q.Where(l => l.Tipo == TipoLancamento.Saida).SumAsync(l => l.Valor, ct);
        var pagina = await q.OrderByDescending(l => l.Data).ThenByDescending(l => l.Id)
            .Select(l => new LancamentoDto(l.Id, l.Data, l.Tipo, l.Origem, l.Descricao, l.CategoriaFinanceira!.Nome, l.Valor,
                l.FormaPagamento, null, l.UsuarioId))
            .PaginarAsync(f.Pagina, f.Tamanho, ct);
        var nomes = await db.NomesUsuariosAsync(pagina.Itens.Select(i => i.UsuarioId), ct);
        return new FluxoCaixaDto(pagina with { Itens = pagina.Itens.Select(i => i with { UsuarioNome = nomes.GetValueOrDefault(i.UsuarioId) }).ToList() },
            entradas, saidas, entradas - saidas);
    }

    /// <summary>Receita ou despesa avulsa já realizada (ex.: conta de luz paga no dia, venda de sucata).</summary>
    public async Task<LancamentoDto> CriarAsync(NovoLancamentoRequest req, CancellationToken ct)
    {
        var categoria = await db.CategoriasFinanceiras.FirstOrDefaultAsync(c => c.Id == req.CategoriaFinanceiraId && c.Ativo, ct)
            ?? throw new RegraNegocioException("Selecione uma categoria válida.");
        if (CategoriasSistema.Contains(categoria.Id))
            throw new RegraNegocioException($"A categoria \"{categoria.Nome}\" é lançada automaticamente pelo sistema.");
        var esperado = req.Tipo == TipoLancamento.Entrada ? TipoCategoriaFinanceira.Receita : TipoCategoriaFinanceira.Despesa;
        if (categoria.Tipo != esperado) throw new RegraNegocioException("A categoria não corresponde ao tipo (receita/despesa).");

        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(relogio.GetUtcNow().UtcDateTime, FusoHorario.Brasilia));
        if (req.Data > hoje) throw new RegraNegocioException("A data não pode ser futura.");
        var caixa = req.Forma == FormaPagamento.Dinheiro ? await caixas.ExigirAbertoAsync(ct) : null;
        var l = new LancamentoFinanceiro
        {
            Data = req.Data is null || req.Data == hoje ? relogio.GetUtcNow().UtcDateTime : FusoHorario.InicioDoDiaUtc(req.Data.Value).AddHours(12),
            Tipo = req.Tipo, Origem = OrigemLancamento.Manual, Descricao = req.Descricao.Trim(), CategoriaFinanceiraId = categoria.Id,
            Valor = Math.Round(req.Valor, 2), FormaPagamento = req.Forma, CaixaId = caixa?.Id,
            UsuarioId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado."),
        };
        db.LancamentosFinanceiros.Add(l);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Lancamento.Manual", nameof(LancamentoFinanceiro), l.Id.ToString(),
            valoresNovos: new { tipo = l.Tipo.ToString(), l.Valor, categoria = categoria.Nome, l.Descricao }, ct: ct);
        return new LancamentoDto(l.Id, l.Data, l.Tipo, l.Origem, l.Descricao, categoria.Nome, l.Valor, l.FormaPagamento, usuario.Nome, l.UsuarioId);
    }

    /// <summary>
    /// Resultado do período: vendas por competência (data da venda, somente concluídas) e despesas/receitas
    /// avulsas pelo regime de caixa (data do pagamento), líquidas de estornos. Compras de mercadorias não
    /// entram como despesa (viram estoque e aparecem no CMV quando vendidas).
    /// </summary>
    public async Task<ResultadoDto> ResultadoAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        if (ate < de) throw new RegraNegocioException("Período inválido.");
        var ini = FusoHorario.InicioDoDiaUtc(de);
        var fim = FusoHorario.FimDoDiaUtc(ate);

        var vendas = db.Vendas.AsNoTracking().Where(v => v.Status == StatusVenda.Concluida && v.Data >= ini && v.Data < fim);
        var qtd = await vendas.CountAsync(ct);
        // O acréscimo do crédito é receita (e a taxa correspondente sai como despesa logo abaixo).
        var bruta = await vendas.SumAsync(v => v.Subtotal + v.Acrescimo, ct);
        var descontos = await vendas.SumAsync(v => v.Desconto, ct);
        var liquida = await vendas.SumAsync(v => v.Total, ct);
        var cmv = await vendas.SumAsync(v => v.CustoTotal, ct);
        var taxas = await vendas.SumAsync(v => v.TotalTaxas, ct);

        var porCategoria = await db.LancamentosFinanceiros.AsNoTracking()
            .Where(l => l.Data >= ini && l.Data < fim && !OrigensDeVenda.Contains(l.Origem)
                        && l.CategoriaFinanceiraId != CategoriasFinanceirasPadrao.ComprasMercadorias
                        && l.CategoriaFinanceiraId != CategoriasFinanceirasPadrao.Vendas)
            .GroupBy(l => new { l.CategoriaFinanceira!.Nome, l.CategoriaFinanceira.Tipo })
            .Select(g => new
            {
                g.Key.Nome, g.Key.Tipo,
                Liquido = g.Sum(l => l.Tipo == TipoLancamento.Saida ? l.Valor : -l.Valor),
            })
            .ToListAsync(ct);

        var despesas = porCategoria.Where(x => x.Tipo == TipoCategoriaFinanceira.Despesa && x.Liquido != 0)
            .OrderByDescending(x => x.Liquido).Select(x => new LinhaResultado(x.Nome, x.Liquido)).ToList();
        var receitas = porCategoria.Where(x => x.Tipo == TipoCategoriaFinanceira.Receita && x.Liquido != 0)
            .Select(x => new LinhaResultado(x.Nome, -x.Liquido)).OrderByDescending(x => x.Valor).ToList();

        var lucroBruto = liquida - cmv;
        var totalDespesas = despesas.Sum(d => d.Valor);
        var totalReceitas = receitas.Sum(r => r.Valor);
        var lucroLiquido = lucroBruto - taxas - totalDespesas + totalReceitas;

        var caixa = db.LancamentosFinanceiros.AsNoTracking().Where(l => l.Data >= ini && l.Data < fim
            && l.Origem != OrigemLancamento.Suprimento && l.Origem != OrigemLancamento.Sangria);
        var entradas = await caixa.Where(l => l.Tipo == TipoLancamento.Entrada).SumAsync(l => l.Valor, ct);
        var saidas = await caixa.Where(l => l.Tipo == TipoLancamento.Saida).SumAsync(l => l.Valor, ct);

        static decimal Pct(decimal parte, decimal todo) => todo == 0 ? 0 : Math.Round(parte / todo * 100, 1);
        return new ResultadoDto(de, ate, qtd, bruta, descontos, liquida, cmv, lucroBruto, Pct(lucroBruto, liquida), taxas, totalDespesas,
            despesas, totalReceitas, receitas, lucroLiquido, Pct(lucroLiquido, liquida), entradas, saidas);
    }
}
