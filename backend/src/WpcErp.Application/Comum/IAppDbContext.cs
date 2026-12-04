using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Comum;

/// <summary>Acesso ao banco usado pelos casos de uso (implementado pelo AppDbContext).</summary>
public interface IAppDbContext
{
    DbSet<Categoria> Categorias { get; }
    DbSet<Produto> Produtos { get; }
    DbSet<ProdutoFoto> ProdutoFotos { get; }
    DbSet<Cliente> Clientes { get; }
    DbSet<Fornecedor> Fornecedores { get; }
    DbSet<MovimentacaoEstoque> MovimentacoesEstoque { get; }
    DbSet<Venda> Vendas { get; }
    DbSet<Domain.Compras.Compra> Compras { get; }
    DbSet<ContaPagar> ContasPagar { get; }
    DbSet<ContaReceber> ContasReceber { get; }
    DbSet<Caixa> Caixas { get; }
    DbSet<CategoriaFinanceira> CategoriasFinanceiras { get; }
    DbSet<LancamentoFinanceiro> LancamentosFinanceiros { get; }
    DbSet<TaxaCartao> TaxasCartao { get; }
    DbSet<Configuracao> Configuracoes { get; }
    DbSet<LogAuditoria> LogsAuditoria { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Bloqueia as linhas dos produtos (SELECT ... FOR UPDATE, em ordem de Id para evitar deadlock)
    /// e devolve-os com o saldo atualizado. Exige transação aberta.
    /// </summary>
    Task<IReadOnlyList<Produto>> BloquearProdutosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, string>> NomesUsuariosAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    /// <summary>% de comissão atual do usuário (0 se não definido).</summary>
    Task<decimal> ComissaoPercentualAsync(Guid usuarioId, CancellationToken ct = default);
}
