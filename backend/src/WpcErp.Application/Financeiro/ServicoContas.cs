using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Financeiro;

namespace WpcErp.Application.Financeiro;

public enum TipoConta { Pagar = 1, Receber = 2 }

public sealed record NovaContaRequest(
    [Required(ErrorMessage = "Informe a descrição."), MaxLength(180)] string Descricao,
    Guid CategoriaFinanceiraId,
    [Range(typeof(decimal), "0.01", "99999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal Valor,
    DateOnly Vencimento,
    [Range(1, 24, ErrorMessage = "Parcelas entre 1 e 24.")] int Parcelas = 1,
    Guid? PessoaId = null);

public sealed record QuitarContaRequest(
    [Range(typeof(decimal), "0.01", "99999999", ErrorMessage = "Valor inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal ValorPago,
    FormaPagamento Forma,
    DateOnly? Data = null);

public sealed record MotivoRequest([Required(ErrorMessage = "Informe o motivo."), MinLength(5, ErrorMessage = "Mínimo de 5 caracteres."), MaxLength(500)] string Motivo);

public sealed record ContaDto(
    Guid Id, TipoConta Tipo, string Descricao, Guid? PessoaId, string? PessoaNome, Guid CategoriaFinanceiraId, string CategoriaNome,
    decimal Valor, DateOnly Vencimento, int Parcela, int TotalParcelas, StatusConta Status, DateTime? QuitadaEm, decimal? ValorPago,
    Guid? CompraId, bool Vencida);

public sealed record FiltroContas(
    StatusConta? Status = StatusConta.Aberta, DateOnly? VencimentoDe = null, DateOnly? VencimentoAte = null, string? Busca = null,
    bool SomenteVencidas = false, int Pagina = 1, int Tamanho = 25);

public sealed record TotaisContasDto(decimal EmAberto, decimal Vencido, decimal VenceHoje, decimal AVencer7Dias);

public sealed record ContasPaginaDto(Pagina<ContaDto> Pagina, TotaisContasDto Totais);

/// <summary>Contas a pagar e a receber: criação manual, quitação (gera lançamento), estorno e cancelamento.</summary>
public sealed class ServicoContas(IAppDbContext db, ServicoCaixa caixas, IUsuarioAtual usuario, IAuditoria auditoria, TimeProvider relogio)
{
    private DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(relogio.GetUtcNow().UtcDateTime, FusoHorario.Brasilia));

    public async Task<ContasPaginaDto> ListarAsync(TipoConta tipo, FiltroContas f, CancellationToken ct)
    {
        var hoje = Hoje;
        var padrao = string.IsNullOrWhiteSpace(f.Busca) ? null : Consultas.PadraoContem(f.Busca);
        Pagina<ContaDto> pagina;
        TotaisContasDto totais;

        // Filtros aplicados na entidade (antes da projeção), para serem traduzidos em SQL.
        if (tipo == TipoConta.Pagar)
        {
            var q = db.ContasPagar.AsNoTracking().AsQueryable();
            if (f.Status is { } s) q = q.Where(c => c.Status == s);
            if (f.VencimentoDe is { } de) q = q.Where(c => c.Vencimento >= de);
            if (f.VencimentoAte is { } ate) q = q.Where(c => c.Vencimento <= ate);
            if (f.SomenteVencidas) q = q.Where(c => c.Status == StatusConta.Aberta && c.Vencimento < hoje);
            if (padrao is not null)
                q = q.Where(c => EF.Functions.Like(c.Descricao.ToLower(), padrao, @"\")
                                 || (c.Fornecedor != null && EF.Functions.Like((c.Fornecedor.NomeFantasia ?? c.Fornecedor.RazaoSocial).ToLower(), padrao, @"\")));
            pagina = await Projetar(q.OrderBy(c => c.Status).ThenBy(c => c.Vencimento).ThenBy(c => c.Parcela)).PaginarAsync(f.Pagina, f.Tamanho, ct);
            var abertas = db.ContasPagar.AsNoTracking().Where(c => c.Status == StatusConta.Aberta);
            totais = new TotaisContasDto(await abertas.SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento < hoje).SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento == hoje).SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento > hoje && c.Vencimento <= hoje.AddDays(7)).SumAsync(c => c.Valor, ct));
        }
        else
        {
            var q = db.ContasReceber.AsNoTracking().AsQueryable();
            if (f.Status is { } s) q = q.Where(c => c.Status == s);
            if (f.VencimentoDe is { } de) q = q.Where(c => c.Vencimento >= de);
            if (f.VencimentoAte is { } ate) q = q.Where(c => c.Vencimento <= ate);
            if (f.SomenteVencidas) q = q.Where(c => c.Status == StatusConta.Aberta && c.Vencimento < hoje);
            if (padrao is not null)
                q = q.Where(c => EF.Functions.Like(c.Descricao.ToLower(), padrao, @"\")
                                 || (c.Cliente != null && EF.Functions.Like(c.Cliente.Nome.ToLower(), padrao, @"\")));
            pagina = await Projetar(q.OrderBy(c => c.Status).ThenBy(c => c.Vencimento).ThenBy(c => c.Parcela)).PaginarAsync(f.Pagina, f.Tamanho, ct);
            var abertas = db.ContasReceber.AsNoTracking().Where(c => c.Status == StatusConta.Aberta);
            totais = new TotaisContasDto(await abertas.SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento < hoje).SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento == hoje).SumAsync(c => c.Valor, ct),
                await abertas.Where(c => c.Vencimento > hoje && c.Vencimento <= hoje.AddDays(7)).SumAsync(c => c.Valor, ct));
        }

        return new ContasPaginaDto(pagina with
        {
            Itens = pagina.Itens.Select(c => c with { Vencida = c.Status == StatusConta.Aberta && c.Vencimento < hoje }).ToList(),
        }, totais);
    }

    public async Task<IReadOnlyList<ContaDto>> CriarAsync(TipoConta tipo, NovaContaRequest req, CancellationToken ct)
    {
        var categoria = await db.CategoriasFinanceiras.FirstOrDefaultAsync(c => c.Id == req.CategoriaFinanceiraId && c.Ativo, ct)
            ?? throw new RegraNegocioException("Selecione uma categoria válida.");
        var esperado = tipo == TipoConta.Pagar ? TipoCategoriaFinanceira.Despesa : TipoCategoriaFinanceira.Receita;
        if (categoria.Tipo != esperado)
            throw new RegraNegocioException(tipo == TipoConta.Pagar ? "Use uma categoria de despesa." : "Use uma categoria de receita.");
        if (req.PessoaId is { } pid && !(tipo == TipoConta.Pagar
                ? await db.Fornecedores.AnyAsync(x => x.Id == pid, ct)
                : await db.Clientes.AnyAsync(x => x.Id == pid, ct)))
            throw new RegraNegocioException(tipo == TipoConta.Pagar ? "Fornecedor não encontrado." : "Cliente não encontrado.");

        var descricao = req.Descricao.Trim();
        var ids = new List<Guid>();
        foreach (var p in Parcelamento.Gerar(Math.Round(req.Valor, 2), req.Parcelas, req.Vencimento))
        {
            var sufixo = req.Parcelas > 1 ? $" ({p.Numero}/{req.Parcelas})" : "";
            if (tipo == TipoConta.Pagar)
            {
                var c = new ContaPagar { Descricao = descricao + sufixo, FornecedorId = req.PessoaId, CategoriaFinanceiraId = categoria.Id,
                    Valor = p.Valor, Vencimento = p.Vencimento, Parcela = p.Numero, TotalParcelas = req.Parcelas };
                db.ContasPagar.Add(c);
                ids.Add(c.Id);
            }
            else
            {
                var c = new ContaReceber { Descricao = descricao + sufixo, ClienteId = req.PessoaId, CategoriaFinanceiraId = categoria.Id,
                    Valor = p.Valor, Vencimento = p.Vencimento, Parcela = p.Numero, TotalParcelas = req.Parcelas };
                db.ContasReceber.Add(c);
                ids.Add(c.Id);
            }
        }
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync($"Conta{tipo}.Criada", "Conta" + tipo, string.Join(",", ids),
            valoresNovos: new { descricao, req.Valor, req.Parcelas, req.Vencimento }, ct: ct);
        return tipo == TipoConta.Pagar
            ? await Projetar(db.ContasPagar.AsNoTracking().Where(c => ids.Contains(c.Id)).OrderBy(c => c.Parcela)).ToListAsync(ct)
            : await Projetar(db.ContasReceber.AsNoTracking().Where(c => ids.Contains(c.Id)).OrderBy(c => c.Parcela)).ToListAsync(ct);
    }

    /// <summary>Quita a conta e registra o lançamento realizado (saída para pagar, entrada para receber).</summary>
    public async Task<ContaDto> QuitarAsync(TipoConta tipo, Guid id, QuitarContaRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var caixa = req.Forma == FormaPagamento.Dinheiro ? await caixas.ExigirAbertoAsync(ct) : null;
        var data = DataLancamento(req.Data);
        var valor = Math.Round(req.ValorPago, 2);

        if (tipo == TipoConta.Pagar)
        {
            var c = await db.ContasPagar.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarQuitacao(c.Status, valor);
            c.Status = StatusConta.Quitada; c.QuitadaEm = data; c.ValorPago = valor;
            Lancar(TipoLancamento.Saida, OrigemLancamento.ContaPagar, c.Id, $"Pagamento: {c.Descricao}", c.CategoriaFinanceiraId, valor, req.Forma, caixa, data);
        }
        else
        {
            var c = await db.ContasReceber.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarQuitacao(c.Status, valor);
            c.Status = StatusConta.Quitada; c.QuitadaEm = data; c.ValorRecebido = valor;
            Lancar(TipoLancamento.Entrada, OrigemLancamento.ContaReceber, c.Id, $"Recebimento: {c.Descricao}", c.CategoriaFinanceiraId, valor, req.Forma, caixa, data);
        }
        await db.SaveChangesAsync(ct); // xmin barra quitação dupla
        await auditoria.RegistrarAsync($"Conta{tipo}.Quitada", "Conta" + tipo, id.ToString(),
            valoresNovos: new { valor, forma = req.Forma.ToString() }, ct: ct);
        await tx.CommitAsync(ct);
        return await ObterAsync(tipo, id, ct);
    }

    /// <summary>Desfaz a quitação: conta volta a "aberta" e é gerado o lançamento inverso.</summary>
    public async Task<ContaDto> EstornarAsync(TipoConta tipo, Guid id, string motivo, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await db.LancamentosFinanceiros
            .Where(l => l.OrigemId == id && l.Origem == (tipo == TipoConta.Pagar ? OrigemLancamento.ContaPagar : OrigemLancamento.ContaReceber))
            .OrderByDescending(l => l.Data).FirstOrDefaultAsync(ct);
        var caixa = original?.FormaPagamento == FormaPagamento.Dinheiro ? await caixas.ExigirAbertoAsync(ct) : null;
        var agora = relogio.GetUtcNow().UtcDateTime;

        if (tipo == TipoConta.Pagar)
        {
            var c = await db.ContasPagar.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarEstorno(c.Status);
            if (c.CompraId is { } compraId && await db.Compras.AnyAsync(x => x.Id == compraId && x.Condicao == CondicaoPagamentoCompra.AVista, ct))
                throw new RegraNegocioException("Pagamento de compra à vista: cancele a compra para estornar.");
            Lancar(TipoLancamento.Entrada, OrigemLancamento.ContaPagar, c.Id, $"Estorno do pagamento: {c.Descricao}", c.CategoriaFinanceiraId,
                c.ValorPago ?? c.Valor, original?.FormaPagamento, caixa, agora);
            c.Status = StatusConta.Aberta; c.QuitadaEm = null; c.ValorPago = null;
        }
        else
        {
            var c = await db.ContasReceber.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarEstorno(c.Status);
            Lancar(TipoLancamento.Saida, OrigemLancamento.ContaReceber, c.Id, $"Estorno do recebimento: {c.Descricao}", c.CategoriaFinanceiraId,
                c.ValorRecebido ?? c.Valor, original?.FormaPagamento, caixa, agora);
            c.Status = StatusConta.Aberta; c.QuitadaEm = null; c.ValorRecebido = null;
        }
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync($"Conta{tipo}.Estornada", "Conta" + tipo, id.ToString(), valoresNovos: new { motivo }, ct: ct);
        await tx.CommitAsync(ct);
        return await ObterAsync(tipo, id, ct);
    }

    public async Task<ContaDto> CancelarAsync(TipoConta tipo, Guid id, string motivo, CancellationToken ct)
    {
        if (tipo == TipoConta.Pagar)
        {
            var c = await db.ContasPagar.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarCancelamento(c.Status);
            if (c.CompraId is not null) throw new RegraNegocioException("Parcela de compra: cancele a compra em Compras.");
            c.Status = StatusConta.Cancelada;
        }
        else
        {
            var c = await db.ContasReceber.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Conta não encontrada.");
            RegrasConta.ValidarCancelamento(c.Status);
            c.Status = StatusConta.Cancelada;
        }
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync($"Conta{tipo}.Cancelada", "Conta" + tipo, id.ToString(), valoresNovos: new { motivo }, ct: ct);
        return await ObterAsync(tipo, id, ct);
    }

    private void Lancar(TipoLancamento tipo, OrigemLancamento origem, Guid origemId, string descricao, Guid categoria, decimal valor,
        FormaPagamento? forma, Caixa? caixa, DateTime data) =>
        db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
        {
            Data = data, Tipo = tipo, Origem = origem, OrigemId = origemId, Descricao = descricao.Length > 200 ? descricao[..200] : descricao,
            CategoriaFinanceiraId = categoria, Valor = valor, FormaPagamento = forma, CaixaId = caixa?.Id,
            UsuarioId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado."),
        });

    /// <summary>Hoje = agora; data passada = meio-dia daquela data. Data futura não é permitida.</summary>
    private DateTime DataLancamento(DateOnly? data)
    {
        if (data is null || data == Hoje) return relogio.GetUtcNow().UtcDateTime;
        if (data > Hoje) throw new RegraNegocioException("A data do pagamento não pode ser futura.");
        return FusoHorario.InicioDoDiaUtc(data.Value).AddHours(12);
    }

    private async Task<ContaDto> ObterAsync(TipoConta tipo, Guid id, CancellationToken ct) => tipo == TipoConta.Pagar
        ? await Projetar(db.ContasPagar.AsNoTracking().Where(c => c.Id == id)).FirstAsync(ct)
        : await Projetar(db.ContasReceber.AsNoTracking().Where(c => c.Id == id)).FirstAsync(ct);

    private static IQueryable<ContaDto> Projetar(IQueryable<ContaPagar> q) => q.Select(c => new ContaDto(c.Id, TipoConta.Pagar,
        c.Descricao, c.FornecedorId, c.Fornecedor != null ? (c.Fornecedor.NomeFantasia ?? c.Fornecedor.RazaoSocial) : null,
        c.CategoriaFinanceiraId, c.CategoriaFinanceira!.Nome, c.Valor, c.Vencimento, c.Parcela, c.TotalParcelas, c.Status, c.QuitadaEm,
        c.ValorPago, c.CompraId, false));

    private static IQueryable<ContaDto> Projetar(IQueryable<ContaReceber> q) => q.Select(c => new ContaDto(c.Id, TipoConta.Receber,
        c.Descricao, c.ClienteId, c.Cliente != null ? c.Cliente.Nome : null, c.CategoriaFinanceiraId, c.CategoriaFinanceira!.Nome,
        c.Valor, c.Vencimento, c.Parcela, c.TotalParcelas, c.Status, c.QuitadaEm, c.ValorRecebido, null, false));
}