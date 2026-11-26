using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Estoque;

namespace WpcErp.Application.Estoque;

public sealed record ItemMovimentacao(Guid ProdutoId, int Quantidade);

public sealed record AjusteEstoqueRequest(
    Guid ProdutoId,
    TipoMovimentacao Tipo,
    [Range(1, 1_000_000, ErrorMessage = "A quantidade deve ser maior que zero.")] int Quantidade,
    [Required(ErrorMessage = "Informe a justificativa."), MinLength(5, ErrorMessage = "Justificativa: mínimo de 5 caracteres."),
     MaxLength(500, ErrorMessage = "Justificativa: máximo de 500 caracteres.")] string Justificativa);

public sealed record MovimentacaoDto(
    Guid Id, DateTime Data, Guid ProdutoId, string Sku, string ProdutoNome, TipoMovimentacao Tipo,
    OrigemMovimentacao Origem, Guid? OrigemId, int Quantidade, int SaldoAnterior, int SaldoPosterior,
    string? Justificativa, Guid UsuarioId, string? UsuarioNome);

public sealed record FiltroMovimentacoes(
    Guid? ProdutoId = null, string? Busca = null, TipoMovimentacao? Tipo = null, OrigemMovimentacao? Origem = null,
    DateOnly? De = null, DateOnly? Ate = null, int Pagina = 1, int Tamanho = 25);

/// <summary>Ponto único de alteração de saldo. Vendas e compras usam <see cref="MovimentarAsync"/>.</summary>
public sealed class ServicoEstoque(IAppDbContext db, IUsuarioAtual usuario, IAuditoria auditoria, TimeProvider relogio)
{
    /// <summary>
    /// Movimenta vários produtos dentro da transação do chamador (bloqueando as linhas).
    /// As movimentações são adicionadas ao contexto; o chamador faz SaveChanges e Commit.
    /// </summary>
    public async Task<IReadOnlyList<MovimentacaoEstoque>> MovimentarAsync(
        TipoMovimentacao tipo, IEnumerable<ItemMovimentacao> itens, OrigemMovimentacao origem, Guid? origemId,
        string? justificativa, bool permitirNegativo, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Movimentações de estoque exigem uma transação aberta.");

        var porProduto = itens.GroupBy(i => i.ProdutoId)
            .Select(g => (ProdutoId: g.Key, Quantidade: g.Sum(i => i.Quantidade)))
            .OrderBy(i => i.ProdutoId)
            .ToList();
        if (porProduto.Count == 0) throw new RegraNegocioException("Nenhum item informado.");

        var produtos = (await db.BloquearProdutosAsync(porProduto.Select(i => i.ProdutoId).ToList(), ct))
            .ToDictionary(p => p.Id);

        var movimentacoes = new List<MovimentacaoEstoque>(porProduto.Count);
        foreach (var (produtoId, quantidade) in porProduto)
        {
            if (!produtos.TryGetValue(produtoId, out var produto))
                throw new NaoEncontradoException("Produto não encontrado.");
            var mov = Registrar(produto, tipo, quantidade, origem, origemId, justificativa, permitirNegativo);
            db.MovimentacoesEstoque.Add(mov);
            movimentacoes.Add(mov);
        }
        return movimentacoes;
    }

    /// <summary>Aplica a movimentação em um produto já bloqueado (ou recém-criado).</summary>
    public MovimentacaoEstoque Registrar(Produto produto, TipoMovimentacao tipo, int quantidade,
        OrigemMovimentacao origem, Guid? origemId, string? justificativa, bool permitirNegativo = false) =>
        produto.Movimentar(tipo, quantidade, origem, origemId, justificativa,
            usuario.Id ?? throw new InvalidOperationException("Usuário não identificado."),
            relogio.GetUtcNow().UtcDateTime, permitirNegativo);

    public async Task<MovimentacaoDto> AjustarAsync(AjusteEstoqueRequest req, bool permitirNegativo, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mov = (await MovimentarAsync(req.Tipo, [new ItemMovimentacao(req.ProdutoId, req.Quantidade)],
            OrigemMovimentacao.AjusteManual, null, req.Justificativa, permitirNegativo, ct)).Single();
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Estoque.Ajuste", nameof(Produto), req.ProdutoId.ToString(),
            new { saldo = mov.SaldoAnterior },
            new { saldo = mov.SaldoPosterior, tipo = req.Tipo.ToString(), req.Quantidade, req.Justificativa }, ct);
        await tx.CommitAsync(ct);

        var p = (await db.Produtos.FindAsync([req.ProdutoId], ct))!;
        return new MovimentacaoDto(mov.Id, mov.Data, p.Id, p.Sku, p.Nome, mov.Tipo, mov.Origem, mov.OrigemId,
            mov.Quantidade, mov.SaldoAnterior, mov.SaldoPosterior, mov.Justificativa, mov.UsuarioId, usuario.Nome);
    }

    public async Task<Pagina<MovimentacaoDto>> ListarAsync(FiltroMovimentacoes f, CancellationToken ct)
    {
        var q = db.MovimentacoesEstoque.AsNoTracking().AsQueryable();
        if (f.ProdutoId is { } pid) q = q.Where(m => m.ProdutoId == pid);
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            var padrao = Consultas.PadraoContem(f.Busca);
            q = q.Where(m => EF.Functions.Like(m.Produto!.Nome.ToLower(), padrao, @"\") || EF.Functions.Like(m.Produto!.Sku.ToLower(), padrao, @"\"));
        }
        if (f.Tipo is { } tipo) q = q.Where(m => m.Tipo == tipo);
        if (f.Origem is { } origem) q = q.Where(m => m.Origem == origem);
        if (f.De is { } de) { var ini = FusoHorario.InicioDoDiaUtc(de); q = q.Where(m => m.Data >= ini); }
        if (f.Ate is { } ate) { var fim = FusoHorario.FimDoDiaUtc(ate); q = q.Where(m => m.Data < fim); }

        var pagina = await q.OrderByDescending(m => m.Data).ThenByDescending(m => m.Id)
            .Select(m => new MovimentacaoDto(m.Id, m.Data, m.ProdutoId, m.Produto!.Sku, m.Produto!.Nome, m.Tipo, m.Origem,
                m.OrigemId, m.Quantidade, m.SaldoAnterior, m.SaldoPosterior, m.Justificativa, m.UsuarioId, null))
            .PaginarAsync(f.Pagina, f.Tamanho, ct);

        var nomes = await db.NomesUsuariosAsync(pagina.Itens.Select(i => i.UsuarioId).Distinct(), ct);
        return pagina with
        {
            Itens = pagina.Itens.Select(i => i with { UsuarioNome = nomes.GetValueOrDefault(i.UsuarioId) }).ToList(),
        };
    }
}
