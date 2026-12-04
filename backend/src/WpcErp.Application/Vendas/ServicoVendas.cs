using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Application.Configuracoes;
using WpcErp.Application.Estoque;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Vendas;

/// <summary>Permissões do usuário que alteram as regras da venda (decididas na API).</summary>
public sealed record AutorizacoesVenda(bool DescontoAcimaLimite, bool EstoqueNegativo);

public sealed class ServicoVendas(
    IAppDbContext db,
    ServicoEstoque estoque,
    ServicoConfiguracoes configuracoes,
    Financeiro.ServicoCaixa caixas,
    IUsuarioAtual usuario,
    IAuditoria auditoria,
    TimeProvider relogio)
{
    /// <summary>Calcula totais, taxas e pendências sem gravar nada (usado pelo PDV a cada alteração).</summary>
    public async Task<SimulacaoVendaDto> SimularAsync(VendaRequest req, AutorizacoesVenda aut, CancellationToken ct)
    {
        var ids = req.Itens.Select(i => i.ProdutoId).Distinct().ToList();
        var produtos = await db.Produtos.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var parametros = await configuracoes.ObterParametrosVendaAsync(ct);
        var r = Calcular(req, produtos, parametros, aut);

        var avisos = new List<string>();
        foreach (var i in r.Itens.Where(i => i.Quantidade > i.Produto.QuantidadeEstoque))
            avisos.Add(aut.EstoqueNegativo
                ? $"{i.Produto.Sku}: estoque disponível {i.Produto.QuantidadeEstoque}. A venda deixará o estoque negativo (informe a justificativa)."
                : $"{i.Produto.Sku}: estoque insuficiente (disponível {i.Produto.QuantidadeEstoque}).");

        var pendencias = r.Pendencias.ToList();
        if (req.ClienteId is null) pendencias.Add(ClienteObrigatorio);
        if (!aut.EstoqueNegativo && r.Itens.Any(i => i.Quantidade > i.Produto.QuantidadeEstoque))
            pendencias.Add("Há itens sem estoque suficiente.");

        return new SimulacaoVendaDto(r.Subtotal, r.DescontoManual, r.DescontoPix, r.Total, r.TotalSePix, r.TotalRecebido,
            r.Restante, r.Troco, r.TotalTaxas,
            r.Itens.Select(i => new ItemSimuladoDto(i.Produto.Id, i.Produto.Sku, i.Produto.Nome, i.Quantidade, i.PrecoUnitario,
                i.Desconto, i.Total, i.Produto.QuantidadeEstoque)).ToList(),
            r.Pagamentos.Select(MapearPagamento).ToList(), pendencias, avisos, r.Acrescimo);
    }

    /// <summary>
    /// Registra a venda em uma única transação: bloqueia os produtos, recalcula com preços do cadastro,
    /// baixa o estoque e lança as receitas/taxas no fluxo de caixa.
    /// </summary>
    public async Task<VendaDetalheDto> RegistrarAsync(VendaRequest req, AutorizacoesVenda aut, CancellationToken ct)
    {
        var vendedorId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado.");
        // Toda venda precisa de cliente (nota fiscal, histórico e pós-venda).
        if (req.ClienteId is not { } clienteId) throw new RegraNegocioException(ClienteObrigatorio);
        if (!await db.Clientes.AnyAsync(c => c.Id == clienteId && c.Ativo, ct))
            throw new RegraNegocioException("Cliente não encontrado ou inativo.");

        var parametros = await configuracoes.ObterParametrosVendaAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Bloqueio antes do cálculo: preço e saldo lidos já protegidos contra alterações concorrentes.
        var produtos = (await db.BloquearProdutosAsync(req.Itens.Select(i => i.ProdutoId).ToList(), ct)).ToDictionary(p => p.Id);
        var calculo = Calcular(req, produtos, parametros, aut);
        var agora = relogio.GetUtcNow().UtcDateTime;
        var venda = calculo.CriarVenda(vendedorId, req.ClienteId, agora, req.Observacao);
        venda.ComissaoPercentual = await db.ComissaoPercentualAsync(vendedorId, ct);
        // Comissão sobre o valor dos produtos: o acréscimo do crédito é repasse da taxa, não venda.
        venda.ComissaoValor = Math.Round((venda.Total - venda.Acrescimo) * venda.ComissaoPercentual / 100m, 2, MidpointRounding.AwayFromZero);
        // Dinheiro só com caixa aberto: o valor entra na conferência do fechamento.
        if (venda.Pagamentos.Any(p => p.Forma == FormaPagamento.Dinheiro))
            venda.CaixaId = (await caixas.ExigirAbertoAsync(ct)).Id;
        db.Vendas.Add(venda);

        await estoque.MovimentarAsync(TipoMovimentacao.Saida,
            venda.Itens.Select(i => new ItemMovimentacao(i.ProdutoId, i.Quantidade)),
            OrigemMovimentacao.Venda, venda.Id, req.JustificativaEstoqueNegativo, aut.EstoqueNegativo, ct);
        await db.SaveChangesAsync(ct); // gera o número sequencial da venda

        foreach (var p in venda.Pagamentos)
            LancarPagamento(venda, p, agora, vendedorId, estorno: false, venda.CaixaId);
        await db.SaveChangesAsync(ct);

        if (calculo.DescontoManual > 0 && calculo.Subtotal > 0
            && calculo.DescontoManual / calculo.Subtotal * 100 > parametros.DescontoMaximoVendedorPercentual)
            await auditoria.RegistrarAsync("Venda.DescontoAcimaLimite", nameof(Venda), venda.Id.ToString(),
                valoresNovos: new { venda.Numero, calculo.Subtotal, calculo.DescontoManual, limite = parametros.DescontoMaximoVendedorPercentual }, ct: ct);
        if (produtos.Values.Any(p => p.QuantidadeEstoque < 0))
            await auditoria.RegistrarAsync("Venda.EstoqueNegativo", nameof(Venda), venda.Id.ToString(),
                valoresNovos: new { venda.Numero, req.JustificativaEstoqueNegativo }, ct: ct);

        await tx.CommitAsync(ct);
        return await ObterAsync(venda.Id, ct);
    }

    private const string ClienteObrigatorio = "Selecione o cliente da venda.";

    /// <summary>
    /// Vincula o cliente a uma venda antiga registrada sem cliente. Só preenche (não troca um cliente já
    /// informado) e não altera valores, estoque nem financeiro.
    /// </summary>
    public async Task<VendaDetalheDto> VincularClienteAsync(Guid id, Guid clienteId, CancellationToken ct)
    {
        var venda = await db.Vendas.FirstOrDefaultAsync(v => v.Id == id, ct)
            ?? throw new NaoEncontradoException("Venda não encontrada.");
        if (venda.ClienteId is not null) throw new RegraNegocioException("Esta venda já tem cliente.");
        if (!await db.Clientes.AnyAsync(c => c.Id == clienteId && c.Ativo, ct))
            throw new RegraNegocioException("Cliente não encontrado ou inativo.");

        venda.ClienteId = clienteId;
        await db.SaveChangesAsync(ct); // xmin: dois vínculos simultâneos geram conflito
        await auditoria.RegistrarAsync("Venda.ClienteVinculado", nameof(Venda), venda.Id.ToString(),
            new { clienteId = (Guid?)null }, new { venda.Numero, clienteId }, ct);
        return await ObterAsync(venda.Id, ct);
    }

    /// <summary>Cancela a venda: estorna estoque e lançamentos financeiros na mesma transação.</summary>
    public async Task<VendaDetalheDto> CancelarAsync(Guid id, string motivo, CancellationToken ct)
    {
        var usuarioId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var venda = await db.Vendas.Include(v => v.Itens).Include(v => v.Pagamentos).FirstOrDefaultAsync(v => v.Id == id, ct)
            ?? throw new NaoEncontradoException("Venda não encontrada.");

        var agora = relogio.GetUtcNow().UtcDateTime;
        venda.Cancelar(motivo, usuarioId, agora);

        await estoque.MovimentarAsync(TipoMovimentacao.Entrada,
            venda.Itens.Select(i => new ItemMovimentacao(i.ProdutoId, i.Quantidade)),
            OrigemMovimentacao.CancelamentoVenda, venda.Id, venda.MotivoCancelamento, permitirNegativo: false, ct);

        // A devolução em dinheiro sai do caixa aberto no momento do cancelamento.
        var caixaEstorno = venda.Pagamentos.Any(p => p.Forma == FormaPagamento.Dinheiro)
            ? (await caixas.ExigirAbertoAsync(ct)).Id : (Guid?)null;
        foreach (var p in venda.Pagamentos)
            LancarPagamento(venda, p, agora, usuarioId, estorno: true, caixaEstorno);

        // O token xmin da venda faz um segundo cancelamento simultâneo falhar com conflito.
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Venda.Cancelada", nameof(Venda), venda.Id.ToString(),
            new { status = StatusVenda.Concluida.ToString() },
            new { status = StatusVenda.Cancelada.ToString(), venda.Numero, venda.Total, motivo = venda.MotivoCancelamento }, ct);
        await tx.CommitAsync(ct);
        return await ObterAsync(venda.Id, ct);
    }

    public async Task<Pagina<VendaResumoDto>> ListarAsync(FiltroVendas f, CancellationToken ct)
    {
        var q = db.Vendas.AsNoTracking().AsQueryable();
        if (f.Numero is { } numero) q = q.Where(v => v.Numero == numero);
        if (f.Status is { } status) q = q.Where(v => v.Status == status);
        if (f.Forma is { } forma) q = q.Where(v => v.Pagamentos.Any(p => p.Forma == forma));
        if (f.VendedorId is { } vendedor) q = q.Where(v => v.VendedorId == vendedor);
        if (f.ClienteId is { } cliente) q = q.Where(v => v.ClienteId == cliente);
        if (f.De is { } de) { var ini = FusoHorario.InicioDoDiaUtc(de); q = q.Where(v => v.Data >= ini); }
        if (f.Ate is { } ate) { var fim = FusoHorario.FimDoDiaUtc(ate); q = q.Where(v => v.Data < fim); }

        var pagina = await q.OrderByDescending(v => v.Numero)
            .Select(v => new VendaResumoDto(v.Id, v.Numero, v.Data, v.Cliente != null ? v.Cliente.Nome : null, v.VendedorId, null,
                v.Status, v.Total, v.Itens.Sum(i => i.Quantidade), v.Pagamentos.Select(p => p.Forma).Distinct().ToList()))
            .PaginarAsync(f.Pagina, f.Tamanho, ct);

        var nomes = await db.NomesUsuariosAsync(pagina.Itens.Select(v => v.VendedorId), ct);
        return pagina with { Itens = pagina.Itens.Select(v => v with { VendedorNome = nomes.GetValueOrDefault(v.VendedorId) }).ToList() };
    }

    public async Task<VendaDetalheDto> ObterAsync(Guid id, CancellationToken ct)
    {
        var v = await db.Vendas.AsNoTracking()
            .Include(x => x.Cliente)
            .Include(x => x.Itens).ThenInclude(i => i.Produto)
            .Include(x => x.Pagamentos)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NaoEncontradoException("Venda não encontrada.");

        var nomes = await db.NomesUsuariosAsync(new[] { v.VendedorId }.Concat(v.CanceladaPorId is { } c ? [c] : []), ct);
        return new VendaDetalheDto(v.Id, v.Numero, v.Data, v.ClienteId, v.Cliente?.Nome, v.Cliente?.Documento,
            v.VendedorId, nomes.GetValueOrDefault(v.VendedorId), v.Status, v.Subtotal, v.Desconto, v.DescontoPix, v.Total,
            v.TotalTaxas, v.Observacao, v.CanceladaEm, v.CanceladaPorId is { } cid ? nomes.GetValueOrDefault(cid) : null,
            v.MotivoCancelamento,
            v.Itens.OrderBy(i => i.Produto!.Nome).Select(i => new VendaItemDto(i.ProdutoId, i.Produto!.Sku, i.Produto.Nome,
                i.Quantidade, i.PrecoUnitario, i.Desconto, i.Total)).ToList(),
            v.Pagamentos.Select(p => new PagamentoDto(p.Forma, p.Valor, p.Parcelas, p.TaxaPercentual, p.ValorTaxa,
                p.ValorLiquido, p.Troco)).ToList(), v.Acrescimo);
    }

    private static ResultadoVenda Calcular(VendaRequest req, IReadOnlyDictionary<Guid, Domain.Cadastros.Produto> produtos,
        ParametrosVenda parametros, AutorizacoesVenda aut)
    {
        var itens = req.Itens.Select(i => new ItemSolicitado(
            produtos.GetValueOrDefault(i.ProdutoId) ?? throw new NaoEncontradoException("Produto não encontrado."),
            i.Quantidade)).ToList();
        var pagamentos = (req.Pagamentos ?? []).Select(p => new PagamentoSolicitado(p.Forma, p.Valor, p.Parcelas)).ToList();
        return CalculadoraVenda.Calcular(itens, req.Desconto, pagamentos, parametros, aut.DescontoAcimaLimite, req.AplicarDescontoPix);
    }

    /// <summary>Receita bruta por forma de pagamento e taxa de cartão como despesa. Estorno inverte os sentidos.</summary>
    private void LancarPagamento(Venda venda, VendaPagamento p, DateTime data, Guid usuarioId, bool estorno, Guid? caixaId)
    {
        // Só o dinheiro pertence à gaveta; PIX/cartão não entram na conferência do caixa.
        caixaId = p.Forma == FormaPagamento.Dinheiro ? caixaId : null;
        var origem = estorno ? OrigemLancamento.CancelamentoVenda : OrigemLancamento.Venda;
        var prefixo = estorno ? "Estorno da venda" : "Venda";
        db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
        {
            Data = data, Tipo = estorno ? TipoLancamento.Saida : TipoLancamento.Entrada, Origem = origem, OrigemId = venda.Id,
            Descricao = $"{prefixo} nº {venda.Numero} — {p.Forma}", CategoriaFinanceiraId = CategoriasFinanceirasPadrao.Vendas,
            Valor = p.Valor, FormaPagamento = p.Forma, CaixaId = caixaId, UsuarioId = usuarioId,
        });
        if (p.ValorTaxa > 0)
            db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
            {
                Data = data, Tipo = estorno ? TipoLancamento.Entrada : TipoLancamento.Saida,
                Origem = estorno ? OrigemLancamento.CancelamentoVenda : OrigemLancamento.TaxaCartao, OrigemId = venda.Id,
                Descricao = $"{(estorno ? "Estorno da taxa" : "Taxa")} {p.Forma} {p.Parcelas}x — venda nº {venda.Numero}",
                CategoriaFinanceiraId = CategoriasFinanceirasPadrao.TaxasCartao,
                Valor = p.ValorTaxa, FormaPagamento = p.Forma, CaixaId = caixaId, UsuarioId = usuarioId,
            });
    }

    private static PagamentoDto MapearPagamento(PagamentoCalculado p) =>
        new(p.Forma, p.Valor, p.Parcelas, p.TaxaPercentual, p.ValorTaxa, p.ValorLiquido, p.Troco);
}
