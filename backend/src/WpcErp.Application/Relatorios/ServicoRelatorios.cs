using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Relatorios;

public sealed record Indicadores(decimal Faturamento, int Vendas, decimal TicketMedio, decimal LucroBruto, decimal MargemBruta);

public sealed record PontoDiario(DateOnly Dia, decimal Faturamento, decimal LucroBruto, int Vendas);

public sealed record ItemRanking(string Rotulo, string? Detalhe, decimal Valor, decimal Quantidade, decimal? Lucro);

public sealed record ComissaoVendedorDto(Guid VendedorId, string Vendedor, int Vendas, decimal TotalVendido, decimal Comissao);

public sealed record DashboardDto(
    DateOnly De, DateOnly Ate, Indicadores Atual, Indicadores Anterior, IReadOnlyList<PontoDiario> Serie,
    IReadOnlyList<ItemRanking> FormasPagamento, IReadOnlyList<ItemRanking> TopProdutos, IReadOnlyList<ItemRanking> Vendedores,
    decimal ValorEstoque, int ProdutosAbaixoMinimo, decimal PagarProximos7Dias, decimal ReceberProximos7Dias, decimal ContasVencidas);

/// <summary>Indicadores e relatórios gerenciais. Somente vendas concluídas (canceladas não são receita).</summary>
public sealed class ServicoRelatorios(IAppDbContext db, TimeProvider relogio)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(relogio.GetUtcNow().UtcDateTime, FusoHorario.Brasilia));

    private IQueryable<Venda> VendasConcluidas(DateOnly de, DateOnly ate)
    {
        var ini = FusoHorario.InicioDoDiaUtc(de);
        var fim = FusoHorario.FimDoDiaUtc(ate);
        return db.Vendas.AsNoTracking().Where(v => v.Status == StatusVenda.Concluida && v.Data >= ini && v.Data < fim);
    }

    public async Task<DashboardDto> DashboardAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        if (ate < de) throw new RegraNegocioException("Período inválido.");
        if (ate.DayNumber - de.DayNumber > 366) throw new RegraNegocioException("Período máximo de 1 ano.");
        var dias = ate.DayNumber - de.DayNumber + 1;
        var anteriorAte = de.AddDays(-1);
        var anteriorDe = anteriorAte.AddDays(-(dias - 1));

        // Faturamento sem o acréscimo do crédito: ele só repassa a taxa da maquininha, não é receita da loja.
        var vendas = await VendasConcluidas(de, ate).Select(v => new { v.Data, Total = v.Total - v.Acrescimo, v.CustoTotal }).ToListAsync(ct);
        var anteriores = await VendasConcluidas(anteriorDe, anteriorAte).Select(v => new { Total = v.Total - v.Acrescimo, v.CustoTotal }).ToListAsync(ct);

        static Indicadores Calcular(IReadOnlyCollection<(decimal Total, decimal Custo)> l)
        {
            var fat = l.Sum(x => x.Total);
            var lucro = fat - l.Sum(x => x.Custo);
            return new Indicadores(fat, l.Count, l.Count == 0 ? 0 : Math.Round(fat / l.Count, 2), lucro,
                fat == 0 ? 0 : Math.Round(lucro / fat * 100, 1));
        }

        var porDia = vendas.GroupBy(v => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(v.Data, FusoHorario.Brasilia)))
            .ToDictionary(g => g.Key, g => (Fat: g.Sum(x => x.Total), Lucro: g.Sum(x => x.Total - x.CustoTotal), Qtd: g.Count()));
        var serie = Enumerable.Range(0, dias).Select(i => de.AddDays(i)).Select(d => porDia.TryGetValue(d, out var p)
            ? new PontoDiario(d, p.Fat, p.Lucro, p.Qtd) : new PontoDiario(d, 0, 0, 0)).ToList();

        var formas = await VendasConcluidas(de, ate).SelectMany(v => v.Pagamentos)
            .GroupBy(p => p.Forma).Select(g => new { Forma = g.Key, Valor = g.Sum(p => p.Valor), Qtd = g.Count() }).ToListAsync(ct);

        var top = await VendasConcluidas(de, ate).SelectMany(v => v.Itens)
            .GroupBy(i => new { i.ProdutoId, i.Produto!.Nome, i.Produto.Sku })
            .Select(g => new { g.Key.Nome, g.Key.Sku, Valor = g.Sum(i => i.Total), Qtd = g.Sum(i => i.Quantidade),
                Lucro = g.Sum(i => i.Total - i.CustoUnitario * i.Quantidade) })
            .OrderByDescending(x => x.Valor).Take(10).ToListAsync(ct);

        var porVendedor = await VendasConcluidas(de, ate).GroupBy(v => v.VendedorId)
            .Select(g => new { Id = g.Key, Valor = g.Sum(v => v.Total - v.Acrescimo), Qtd = g.Count() }).OrderByDescending(x => x.Valor).ToListAsync(ct);
        var nomes = await db.NomesUsuariosAsync(porVendedor.Select(v => v.Id), ct);

        var hoje = Hoje;
        var limite = hoje.AddDays(7);
        return new DashboardDto(de, ate,
            Calcular(vendas.Select(v => (v.Total, v.CustoTotal)).ToList()),
            Calcular(anteriores.Select(v => (v.Total, v.CustoTotal)).ToList()),
            serie,
            formas.OrderByDescending(f => f.Valor).Select(f => new ItemRanking(NomeForma(f.Forma), null, f.Valor, f.Qtd, null)).ToList(),
            top.Select(t => new ItemRanking(t.Nome, t.Sku, t.Valor, t.Qtd, t.Lucro)).ToList(),
            porVendedor.Select(v => new ItemRanking(nomes.GetValueOrDefault(v.Id) ?? "—", null, v.Valor, v.Qtd, null)).ToList(),
            await db.Produtos.AsNoTracking().Where(p => p.Ativo && p.QuantidadeEstoque > 0).SumAsync(p => p.QuantidadeEstoque * p.CustoAquisicao, ct),
            await db.Produtos.AsNoTracking().CountAsync(p => p.Ativo && p.QuantidadeEstoque <= p.EstoqueMinimo, ct),
            await db.ContasPagar.AsNoTracking().Where(c => c.Status == StatusConta.Aberta && c.Vencimento >= hoje && c.Vencimento <= limite).SumAsync(c => c.Valor, ct),
            await db.ContasReceber.AsNoTracking().Where(c => c.Status == StatusConta.Aberta && c.Vencimento >= hoje && c.Vencimento <= limite).SumAsync(c => c.Valor, ct),
            await db.ContasPagar.AsNoTracking().Where(c => c.Status == StatusConta.Aberta && c.Vencimento < hoje).SumAsync(c => c.Valor, ct));
    }

    /// <summary>Comissões por vendedor no período (somente vendas concluídas; canceladas não geram comissão).</summary>
    public async Task<IReadOnlyList<ComissaoVendedorDto>> ComissoesAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        if (ate < de) throw new RegraNegocioException("Período inválido.");
        if (ate.DayNumber - de.DayNumber > 366) throw new RegraNegocioException("Período máximo de 1 ano.");
        var linhas = await VendasConcluidas(de, ate).GroupBy(v => v.VendedorId)
            // Mesma base da comissão (ServicoVendas): valor dos produtos, sem o acréscimo do crédito.
            .Select(g => new { Id = g.Key, Qtd = g.Count(), Total = g.Sum(v => v.Total - v.Acrescimo), Comissao = g.Sum(v => v.ComissaoValor) })
            .ToListAsync(ct);
        var nomes = await db.NomesUsuariosAsync(linhas.Select(l => l.Id), ct);
        return linhas
            .Select(l => new ComissaoVendedorDto(l.Id, nomes.GetValueOrDefault(l.Id) ?? "—", l.Qtd, l.Total, l.Comissao))
            .OrderByDescending(l => l.TotalVendido).ToList();
    }

    public async Task<byte[]> ComissoesCsvAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var linhas = await ComissoesAsync(de, ate, ct);
        return Csv(["Vendedor", "Vendas", "Total vendido", "Comissão"],
            linhas.Select(l => new object?[] { l.Vendedor, l.Vendas, l.TotalVendido, l.Comissao }));
    }

    // ---------- Exportações CSV (Excel pt-BR: separador ";", vírgula decimal, UTF-8 com BOM) ----------

    public async Task<byte[]> VendasCsvAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var ini = FusoHorario.InicioDoDiaUtc(de);
        var fim = FusoHorario.FimDoDiaUtc(ate);
        var linhas = await db.Vendas.AsNoTracking().Where(v => v.Data >= ini && v.Data < fim).OrderBy(v => v.Numero)
            .Select(v => new { v.Numero, v.Data, Cliente = v.Cliente != null ? v.Cliente.Nome : null, v.VendedorId, v.Status, v.Subtotal,
                v.Desconto, v.Acrescimo, v.Total, v.TotalTaxas, v.CustoTotal, Formas = v.Pagamentos.Select(p => p.Forma).ToList() })
            .ToListAsync(ct);
        var nomes = await db.NomesUsuariosAsync(linhas.Select(l => l.VendedorId), ct);
        return Csv(["Número", "Data", "Cliente", "Vendedor", "Situação", "Subtotal", "Desconto", "Acréscimo crédito", "Total", "Taxas cartão", "Custo", "Lucro bruto", "Pagamento"],
            linhas.Select(l => new object?[]
            {
                l.Numero, TimeZoneInfo.ConvertTimeFromUtc(l.Data, FusoHorario.Brasilia), l.Cliente, nomes.GetValueOrDefault(l.VendedorId),
                l.Status == StatusVenda.Concluida ? "Concluída" : "Cancelada", l.Subtotal, l.Desconto, l.Acrescimo, l.Total, l.TotalTaxas, l.CustoTotal,
                l.Status == StatusVenda.Concluida ? l.Total - l.Acrescimo - l.CustoTotal : 0m, string.Join(" + ", l.Formas.Distinct().Select(NomeForma)),
            }));
    }

    public async Task<byte[]> ProdutosVendidosCsvAsync(DateOnly de, DateOnly ate, CancellationToken ct)
    {
        var linhas = await VendasConcluidas(de, ate).SelectMany(v => v.Itens)
            .GroupBy(i => new { i.Produto!.Sku, i.Produto.Nome, Categoria = i.Produto.Categoria!.Nome })
            .Select(g => new { g.Key.Sku, g.Key.Nome, g.Key.Categoria, Qtd = g.Sum(i => i.Quantidade), Faturamento = g.Sum(i => i.Total),
                Custo = g.Sum(i => i.CustoUnitario * i.Quantidade) })
            .OrderByDescending(x => x.Faturamento).ToListAsync(ct);
        return Csv(["Código", "Produto", "Categoria", "Quantidade", "Faturamento", "Custo", "Lucro bruto", "Margem %"],
            linhas.Select(l => new object?[]
            {
                l.Sku, l.Nome, l.Categoria, l.Qtd, l.Faturamento, l.Custo, l.Faturamento - l.Custo,
                l.Faturamento == 0 ? 0m : Math.Round((l.Faturamento - l.Custo) / l.Faturamento * 100, 1),
            }));
    }

    public async Task<byte[]> EstoqueCsvAsync(CancellationToken ct)
    {
        var linhas = await db.Produtos.AsNoTracking().Where(p => p.Ativo).OrderBy(p => p.Nome)
            .Select(p => new { p.Sku, p.Nome, p.CodigoCor, Categoria = p.Categoria!.Nome, p.QuantidadeEstoque, p.EstoqueMinimo, p.CustoAquisicao, p.PrecoVenda })
            .ToListAsync(ct);
        return Csv(["Código", "Produto", "Cor", "Categoria", "Estoque", "Mínimo", "Custo médio", "Valor em estoque", "Preço de venda", "Situação"],
            linhas.Select(l => new object?[]
            {
                l.Sku, l.Nome, l.CodigoCor, l.Categoria, l.QuantidadeEstoque, l.EstoqueMinimo, l.CustoAquisicao,
                Math.Max(0, l.QuantidadeEstoque) * l.CustoAquisicao, l.PrecoVenda,
                l.QuantidadeEstoque <= l.EstoqueMinimo ? "Abaixo do mínimo" : "OK",
            }));
    }

    private static byte[] Csv(string[] cabecalho, IEnumerable<object?[]> linhas)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', cabecalho.Select(Celula)));
        foreach (var l in linhas)
            sb.AppendLine(string.Join(';', l.Select(v => Celula(v switch
            {
                null => "",
                decimal d => d.ToString("0.00", PtBr),
                DateTime dt => dt.ToString("dd/MM/yyyy HH:mm", PtBr),
                _ => Convert.ToString(v, PtBr) ?? "",
            }))));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    /// <summary>Escapa aspas/separadores e neutraliza injeção de fórmulas (=, +, -, @) ao abrir no Excel.</summary>
    internal static string Celula(string valor)
    {
        if (valor.Length > 0 && "=+-@\t\r".Contains(valor[0]) && !decimal.TryParse(valor, NumberStyles.Number, PtBr, out _))
            valor = "'" + valor;
        return valor.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + valor.Replace("\"", "\"\"") + "\"" : valor;
    }

    private static string NomeForma(FormaPagamento f) => f switch
    {
        FormaPagamento.Pix => "PIX", FormaPagamento.Dinheiro => "Dinheiro", FormaPagamento.Debito => "Débito", _ => "Crédito",
    };
}
