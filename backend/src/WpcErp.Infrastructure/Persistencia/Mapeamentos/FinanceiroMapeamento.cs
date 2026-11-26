using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Vendas;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Infrastructure.Persistencia.Mapeamentos;

internal sealed class CategoriaFinanceiraMapeamento : IEntityTypeConfiguration<CategoriaFinanceira>
{
    private static readonly DateTime DataSeed = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<CategoriaFinanceira> b)
    {
        b.ToTable("CategoriasFinanceiras");
        b.Property(x => x.Nome).HasMaxLength(100);
        b.HasIndex(x => new { x.Tipo, x.Nome }).IsUnique();

        CategoriaFinanceira C(Guid id, string nome, TipoCategoriaFinanceira tipo) =>
            new() { Id = id, Nome = nome, Tipo = tipo, CriadoEm = DataSeed };
        const TipoCategoriaFinanceira R = TipoCategoriaFinanceira.Receita, D = TipoCategoriaFinanceira.Despesa;
        b.HasData(
            C(CategoriasFinanceirasPadrao.Vendas, "Vendas", R),
            C(CategoriasFinanceirasPadrao.OutrasReceitas, "Outras receitas", R),
            C(CategoriasFinanceirasPadrao.TaxasCartao, "Taxas de cartão", D),
            C(CategoriasFinanceirasPadrao.ComprasMercadorias, "Compras de mercadorias", D),
            C(CategoriasFinanceirasPadrao.Aluguel, "Aluguel", D),
            C(CategoriasFinanceirasPadrao.ContasConsumo, "Energia, água e internet", D),
            C(CategoriasFinanceirasPadrao.Salarios, "Salários e encargos", D),
            C(CategoriasFinanceirasPadrao.Impostos, "Impostos", D),
            C(CategoriasFinanceirasPadrao.OutrasDespesas, "Outras despesas", D),
            C(CategoriasFinanceirasPadrao.TransferenciasCaixa, "Suprimento e sangria de caixa", TipoCategoriaFinanceira.Transferencia));
    }
}

internal sealed class ContaPagarMapeamento : IEntityTypeConfiguration<ContaPagar>
{
    public void Configure(EntityTypeBuilder<ContaPagar> b)
    {
        b.ToTable("ContasPagar", t => t.HasCheckConstraint("CK_ContasPagar_Valor",
            "\"Valor\" > 0 AND (\"ValorPago\" IS NULL OR \"ValorPago\" >= 0) AND \"Parcela\" BETWEEN 1 AND \"TotalParcelas\""));
        b.HasIndex(x => x.CompraId);
        b.Property(x => x.Versao).IsRowVersion();
        b.Property(x => x.Descricao).HasMaxLength(200);
        b.HasOne(x => x.Fornecedor).WithMany().HasForeignKey(x => x.FornecedorId);
        b.HasOne<Compra>().WithMany().HasForeignKey(x => x.CompraId);
        b.HasOne(x => x.CategoriaFinanceira).WithMany().HasForeignKey(x => x.CategoriaFinanceiraId);
        b.HasIndex(x => new { x.Status, x.Vencimento });
    }
}

internal sealed class ContaReceberMapeamento : IEntityTypeConfiguration<ContaReceber>
{
    public void Configure(EntityTypeBuilder<ContaReceber> b)
    {
        b.ToTable("ContasReceber", t => t.HasCheckConstraint("CK_ContasReceber_Valor",
            "\"Valor\" > 0 AND (\"ValorRecebido\" IS NULL OR \"ValorRecebido\" >= 0) AND \"Parcela\" BETWEEN 1 AND \"TotalParcelas\""));
        b.Property(x => x.Descricao).HasMaxLength(200);
        b.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId);
        b.HasOne<Venda>().WithMany().HasForeignKey(x => x.VendaId);
        b.Property(x => x.Versao).IsRowVersion();
        b.HasOne(x => x.CategoriaFinanceira).WithMany().HasForeignKey(x => x.CategoriaFinanceiraId);
        b.HasIndex(x => new { x.Status, x.Vencimento });
    }
}

internal sealed class LancamentoFinanceiroMapeamento : IEntityTypeConfiguration<LancamentoFinanceiro>
{
    public void Configure(EntityTypeBuilder<LancamentoFinanceiro> b)
    {
        b.ToTable("LancamentosFinanceiros", t =>
            t.HasCheckConstraint("CK_LancamentosFinanceiros_Valor", "\"Valor\" > 0"));
        b.Property(x => x.Descricao).HasMaxLength(200);
        b.HasOne(x => x.CategoriaFinanceira).WithMany().HasForeignKey(x => x.CategoriaFinanceiraId);
        b.HasOne<Caixa>().WithMany().HasForeignKey(x => x.CaixaId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
        b.HasIndex(x => x.Data);
        b.HasIndex(x => new { x.Origem, x.OrigemId });
    }
}

internal sealed class CaixaMapeamento : IEntityTypeConfiguration<Caixa>
{
    public void Configure(EntityTypeBuilder<Caixa> b)
    {
        b.ToTable("Caixas", t => t.HasCheckConstraint("CK_Caixas_Abertura", "\"ValorAbertura\" >= 0"));
        b.Property(x => x.Observacao).HasMaxLength(500);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AbertoPorId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.FechadoPorId);
        b.Property(x => x.Versao).IsRowVersion();
        // Apenas um caixa aberto por vez.
        b.HasIndex(x => x.Status).IsUnique().HasFilter("\"Status\" = 1");
    }
}

internal sealed class TaxaCartaoMapeamento : IEntityTypeConfiguration<TaxaCartao>
{
    public void Configure(EntityTypeBuilder<TaxaCartao> b)
    {
        b.ToTable("TaxasCartao", t => t.HasCheckConstraint("CK_TaxasCartao_Valores",
            "\"Percentual\" BETWEEN 0 AND 100 AND \"Parcelas\" BETWEEN 1 AND 24 AND \"Forma\" IN (3, 4)"));
        b.Property(x => x.Percentual).HasPrecision(5, 2);
        b.HasIndex(x => new { x.Forma, x.Parcelas }).IsUnique();
    }
}
