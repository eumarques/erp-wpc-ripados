using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Domain.Vendas;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Infrastructure.Persistencia;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    TimeProvider relogio,
    IUsuarioAtual? usuarioAtual = null)
    : IdentityDbContext<Usuario, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public async Task<IReadOnlyList<Produto>> BloquearProdutosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("O bloqueio de produtos exige uma transação aberta.");
        var lista = ids.Distinct().OrderBy(i => i).ToArray();

        // Bloqueia em ordem de Id: duas vendas simultâneas nunca se bloqueiam mutuamente (sem deadlock).
        await Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Produtos\" WHERE \"Id\" = ANY({lista}) ORDER BY \"Id\" FOR UPDATE", ct);

        // Instâncias rastreadas e inalteradas podem ter saldo antigo: recarrega após obter o bloqueio.
        // As já modificadas nesta transação foram lidas sob bloqueio e não podem perder as alterações
        // (ex.: custo médio recalculado antes da entrada de estoque).
        foreach (var entry in ChangeTracker.Entries<Produto>()
                     .Where(e => lista.Contains(e.Entity.Id) && e.State == EntityState.Unchanged).ToList())
            await entry.ReloadAsync(ct);

        return await Produtos.Where(p => lista.Contains(p.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> NomesUsuariosAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var lista = ids.Distinct().ToList();
        return await Users.AsNoTracking().Where(u => lista.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.NomeCompleto, ct);
    }

    public Task<decimal> ComissaoPercentualAsync(Guid usuarioId, CancellationToken ct = default) =>
        Users.AsNoTracking().Where(u => u.Id == usuarioId).Select(u => u.ComissaoPercentual).FirstOrDefaultAsync(ct);

    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<ProdutoFoto> ProdutoFotos => Set<ProdutoFoto>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<MovimentacaoEstoque> MovimentacoesEstoque => Set<MovimentacaoEstoque>();
    public DbSet<Venda> Vendas => Set<Venda>();
    public DbSet<VendaItem> VendaItens => Set<VendaItem>();
    public DbSet<VendaPagamento> VendaPagamentos => Set<VendaPagamento>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<CompraItem> CompraItens => Set<CompraItem>();
    public DbSet<CategoriaFinanceira> CategoriasFinanceiras => Set<CategoriaFinanceira>();
    public DbSet<ContaPagar> ContasPagar => Set<ContaPagar>();
    public DbSet<ContaReceber> ContasReceber => Set<ContaReceber>();
    public DbSet<LancamentoFinanceiro> LancamentosFinanceiros => Set<LancamentoFinanceiro>();
    public DbSet<Caixa> Caixas => Set<Caixa>();
    public DbSet<TaxaCartao> TaxasCartao => Set<TaxaCartao>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<LogAuditoria> LogsAuditoria => Set<LogAuditoria>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Dinheiro sempre decimal exato; percentuais sobrescrevem para (5,2) no mapeamento.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Nada é excluído em cascata: histórico financeiro e de estoque é preservado.
        foreach (var fk in builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            if (!fk.IsOwnership && fk.DeleteBehavior == DeleteBehavior.Cascade
                && fk.DeclaringEntityType.ClrType.Namespace?.StartsWith("WpcErp.Domain") == true)
                fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        PreencherAuditoria();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        PreencherAuditoria();
        return base.SaveChanges();
    }

    private void PreencherAuditoria()
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var usuarioId = usuarioAtual?.Id;

        foreach (var entry in ChangeTracker.Entries<Entidade>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CriadoEm = agora;
                entry.Entity.CriadoPorId ??= usuarioId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.AtualizadoEm = agora;
                entry.Entity.AtualizadoPorId = usuarioId;
                entry.Property(e => e.CriadoEm).IsModified = false;
                entry.Property(e => e.CriadoPorId).IsModified = false;
            }
        }
    }
}
