using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Vendas;

/// <summary>Parâmetros de negócio vindos da tabela de configurações (nada fixo no código).</summary>
public sealed record ParametrosVenda(
    decimal DescontoPixPercentual,
    decimal DescontoMaximoVendedorPercentual,
    int MaximoParcelasCredito,
    IReadOnlyDictionary<(FormaPagamento Forma, int Parcelas), decimal> TaxasCartao);

public sealed record ItemSolicitado(Produto Produto, int Quantidade);

public sealed record PagamentoSolicitado(FormaPagamento Forma, decimal Valor, int Parcelas = 1);

public sealed record ItemCalculado(Produto Produto, int Quantidade, decimal PrecoUnitario, decimal CustoUnitario,
    decimal Bruto, decimal Desconto, decimal Total);

public sealed record PagamentoCalculado(FormaPagamento Forma, decimal Valor, int Parcelas, decimal TaxaPercentual,
    decimal ValorTaxa, decimal ValorLiquido, decimal Troco);

public sealed record ResultadoVenda(
    decimal Subtotal, decimal DescontoManual, decimal DescontoPix, decimal Total, decimal TotalSePix,
    decimal CustoTotal, decimal TotalTaxas, decimal TotalRecebido, decimal Restante, decimal Troco,
    IReadOnlyList<ItemCalculado> Itens, IReadOnlyList<PagamentoCalculado> Pagamentos, IReadOnlyList<string> Pendencias,
    decimal Acrescimo = 0)
{
    public bool Valido => Pendencias.Count == 0;

    public Venda CriarVenda(Guid vendedorId, Guid? clienteId, DateTime data, string? observacao)
    {
        if (!Valido) throw new RegraNegocioException(string.Join(" ", Pendencias));
        var venda = new Venda
        {
            Data = data,
            VendedorId = vendedorId,
            ClienteId = clienteId,
            Subtotal = Subtotal,
            Desconto = DescontoManual + DescontoPix,
            DescontoPix = DescontoPix,
            Total = Total,
            Acrescimo = Acrescimo,
            TotalTaxas = TotalTaxas,
            CustoTotal = CustoTotal,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim(),
        };
        venda.Itens = Itens.Select(i => new VendaItem
        {
            VendaId = venda.Id, ProdutoId = i.Produto.Id, Quantidade = i.Quantidade, PrecoUnitario = i.PrecoUnitario,
            CustoUnitario = i.CustoUnitario, Desconto = i.Desconto, Total = i.Total,
        }).ToList();
        venda.Pagamentos = Pagamentos.Select(p => new VendaPagamento
        {
            VendaId = venda.Id, Forma = p.Forma, Valor = p.Valor, Parcelas = p.Parcelas, TaxaPercentual = p.TaxaPercentual,
            ValorTaxa = p.ValorTaxa, ValorLiquido = p.ValorLiquido, Troco = p.Troco,
        }).ToList();
        return venda;
    }
}

/// <summary>
/// Regras de preço, desconto e pagamento da venda. Fonte única dos totais: usada na simulação do PDV
/// e no registro. Preço e custo vêm sempre do cadastro do produto, nunca do cliente.
/// </summary>
public static class CalculadoraVenda
{
    public const int MaximoItens = 200;

    public static ResultadoVenda Calcular(
        IReadOnlyList<ItemSolicitado> itens, decimal descontoManual, IReadOnlyList<PagamentoSolicitado> pagamentos,
        ParametrosVenda parametros, bool podeDescontoAcimaLimite, bool aplicarDescontoPix = true)
    {
        if (itens.Count == 0) throw new RegraNegocioException("Adicione pelo menos um produto.");
        if (itens.Count > MaximoItens) throw new RegraNegocioException($"Máximo de {MaximoItens} itens por venda.");
        if (itens.Any(i => i.Quantidade <= 0)) throw new RegraNegocioException("A quantidade deve ser maior que zero.");
        if (itens.GroupBy(i => i.Produto.Id).Any(g => g.Count() > 1))
            throw new RegraNegocioException("Produto repetido na venda: ajuste a quantidade em uma única linha.");
        if (descontoManual < 0) throw new RegraNegocioException("O desconto não pode ser negativo.");

        var pendencias = new List<string>();
        foreach (var i in itens.Where(i => !i.Produto.Ativo))
            pendencias.Add($"O produto {i.Produto.Sku} está inativo e não pode ser vendido.");

        var subtotal = itens.Sum(i => Arredondar(i.Produto.PrecoVenda * i.Quantidade));
        var custoTotal = itens.Sum(i => Arredondar(i.Produto.CustoAquisicao * i.Quantidade));
        descontoManual = Arredondar(descontoManual);

        if (descontoManual > subtotal)
            pendencias.Add("O desconto não pode ser maior que o subtotal.");
        else if (subtotal > 0 && !podeDescontoAcimaLimite
                 && descontoManual / subtotal * 100 > parametros.DescontoMaximoVendedorPercentual)
            pendencias.Add($"Desconto acima do limite de {parametros.DescontoMaximoVendedorPercentual:0.##}% exige autorização.");

        // Regras da loja: uma única forma de pagamento por venda e desconto somente no PIX.
        if (pagamentos.Count > 1)
            pendencias.Add("A venda aceita somente uma forma de pagamento.");
        if (descontoManual > 0 && pagamentos.Any(p => p.Forma != FormaPagamento.Pix))
            pendencias.Add("Desconto só é permitido no pagamento em PIX.");

        var baseAposDesconto = Math.Max(0, subtotal - descontoManual);
        var descontoSePix = Arredondar(baseAposDesconto * parametros.DescontoPixPercentual / 100);
        var integralPix = pagamentos.Count > 0 && pagamentos.All(p => p.Forma == FormaPagamento.Pix);
        // Desconto PIX é opcional: o operador decide no PDV se concede (só vale com a venda toda no PIX).
        var descontoPix = integralPix && aplicarDescontoPix ? descontoSePix : 0m;

        // Crédito: a taxa da maquininha é repassada ao cliente como acréscimo sobre o valor dos produtos.
        // A loja recebe o valor dos produtos; o acréscimo cobre exatamente a taxa.
        var credito = pagamentos.Count == 1 && pagamentos[0].Forma == FormaPagamento.Credito ? pagamentos[0] : null;
        var taxaCredito = credito is not null && parametros.TaxasCartao.TryGetValue((FormaPagamento.Credito, credito.Parcelas), out var t) ? t : 0m;
        var acrescimo = Arredondar((baseAposDesconto - descontoPix) * taxaCredito / 100);
        var total = baseAposDesconto - descontoPix + acrescimo;

        var itensCalculados = Ratear(itens, Math.Min(subtotal, descontoManual + descontoPix));
        var pagamentosCalculados = CalcularPagamentos(pagamentos, total, acrescimo, parametros, pendencias,
            out var recebido, out var restante, out var troco);

        return new ResultadoVenda(
            subtotal, Math.Min(descontoManual, subtotal), descontoPix, total, baseAposDesconto - descontoSePix, custoTotal,
            pagamentosCalculados.Sum(p => p.ValorTaxa), recebido, restante, troco,
            itensCalculados, pagamentosCalculados, pendencias, acrescimo);
    }

    private static List<PagamentoCalculado> CalcularPagamentos(
        IReadOnlyList<PagamentoSolicitado> solicitados, decimal total, decimal acrescimoCredito, ParametrosVenda parametros, List<string> pendencias,
        out decimal recebido, out decimal restante, out decimal troco)
    {
        recebido = restante = troco = 0;
        if (solicitados.Count == 0)
        {
            pendencias.Add("Informe a forma de pagamento.");
            restante = total;
            return [];
        }
        if (solicitados.Any(p => Arredondar(p.Valor) <= 0))
        {
            pendencias.Add("Os valores dos pagamentos devem ser maiores que zero.");
            restante = total;
            return [];
        }

        // Dinheiro é consolidado em um único pagamento (o troco sai dele).
        var dinheiro = Arredondar(solicitados.Where(p => p.Forma == FormaPagamento.Dinheiro).Sum(p => p.Valor));
        var outros = solicitados.Where(p => p.Forma != FormaPagamento.Dinheiro).ToList();
        var somaOutros = outros.Sum(p => Arredondar(p.Valor));

        recebido = somaOutros + dinheiro;
        if (somaOutros > total)
            pendencias.Add("Pagamentos em PIX/cartão não podem ultrapassar o total da venda.");
        restante = Math.Max(0, total - recebido);
        if (restante > 0) pendencias.Add($"Faltam {Moeda(restante)} para completar o pagamento.");
        troco = somaOutros <= total ? Math.Max(0, recebido - total) : 0;
        var dinheiroAplicado = dinheiro - troco;
        if (dinheiro > 0 && dinheiroAplicado <= 0 && somaOutros <= total)
            pendencias.Add("O pagamento em dinheiro não é necessário: o total já foi coberto.");

        var resultado = new List<PagamentoCalculado>();
        foreach (var p in outros)
        {
            var parcelas = p.Parcelas;
            if (p.Forma == FormaPagamento.Credito)
            {
                if (parcelas < 1 || parcelas > parametros.MaximoParcelasCredito)
                    pendencias.Add($"Crédito: parcelas devem estar entre 1 e {parametros.MaximoParcelasCredito}.");
            }
            else if (parcelas != 1)
            {
                pendencias.Add($"{Nome(p.Forma)} não aceita parcelamento.");
                parcelas = 1;
            }

            var valor = Arredondar(p.Valor);
            var taxa = 0m;
            if (p.Forma is FormaPagamento.Debito or FormaPagamento.Credito)
            {
                if (!parametros.TaxasCartao.TryGetValue((p.Forma, parcelas), out taxa))
                    pendencias.Add($"Taxa da maquininha não configurada para {Nome(p.Forma)} {parcelas}x. Configure em Configurações.");
            }
            // Crédito: a taxa é o acréscimo pago pelo cliente (calculado sobre o valor dos produtos).
            var valorTaxa = p.Forma == FormaPagamento.Credito ? Math.Min(valor, acrescimoCredito) : Arredondar(valor * taxa / 100);
            resultado.Add(new PagamentoCalculado(p.Forma, valor, parcelas, taxa, valorTaxa, valor - valorTaxa, 0));
        }
        if (dinheiro > 0)
            resultado.Add(new PagamentoCalculado(FormaPagamento.Dinheiro, Math.Max(0, dinheiroAplicado), 1, 0, 0,
                Math.Max(0, dinheiroAplicado), troco));
        return resultado;
    }

    /// <summary>Distribui o desconto proporcionalmente ao valor de cada item; o resíduo de arredondamento vai para o maior item.</summary>
    private static List<ItemCalculado> Ratear(IReadOnlyList<ItemSolicitado> itens, decimal desconto)
    {
        var brutos = itens.Select(i => Arredondar(i.Produto.PrecoVenda * i.Quantidade)).ToList();
        var subtotal = brutos.Sum();
        var descontos = brutos.Select(b => subtotal > 0 ? Math.Floor(desconto * b / subtotal * 100) / 100 : 0m).ToList();
        if (itens.Count > 0)
        {
            var maior = brutos.IndexOf(brutos.Max());
            descontos[maior] += desconto - descontos.Sum();
        }
        return itens.Select((i, k) => new ItemCalculado(i.Produto, i.Quantidade, i.Produto.PrecoVenda, i.Produto.CustoAquisicao,
            brutos[k], descontos[k], brutos[k] - descontos[k])).ToList();
    }

    private static string Nome(FormaPagamento f) => f switch
    {
        FormaPagamento.Pix => "PIX",
        FormaPagamento.Dinheiro => "Dinheiro",
        FormaPagamento.Debito => "Débito",
        _ => "Crédito",
    };

    public static decimal Arredondar(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static readonly System.Globalization.CultureInfo PtBr = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
    private static string Moeda(decimal v) => v.ToString("C2", PtBr);
}
