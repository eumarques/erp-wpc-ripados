using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Vendas;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Infrastructure.Persistencia.Mapeamentos;

internal sealed class MovimentacaoEstoqueMapeamento : IEntityTypeConfiguration<MovimentacaoEstoque>
{
    public void Configure(EntityTypeBuilder<MovimentacaoEstoque> b)
    {
        b.ToTable("MovimentacoesEstoque", t =>
            t.HasCheckConstraint("CK_MovimentacoesEstoque_Quantidade", "\"Quantidade\" > 0"));
        b.Property(x => x.Justificativa).HasMaxLength(500);
        b.HasOne(x => x.Produto).WithMany().HasForeignKey(x => x.ProdutoId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
        b.HasIndex(x => new { x.ProdutoId, x.Data });
        b.HasIndex(x => new { x.Origem, x.OrigemId });
    }
}

internal sealed class VendaMapeamento : IEntityTypeConfiguration<Venda>
{
    public void Configure(EntityTypeBuilder<Venda> b)
    {
        b.Property(x => x.ComissaoPercentual).HasPrecision(5, 2);
        b.ToTable(t => t.HasCheckConstraint("CK_Vendas_Comissao", "\"ComissaoPercentual\" BETWEEN 0 AND 100 AND \"ComissaoValor\" >= 0"));
        b.HasIndex(x => new { x.VendedorId, x.Data });
        b.Property(x => x.Numero).UseIdentityAlwaysColumn();
        b.HasIndex(x => x.Numero).IsUnique();
        b.HasIndex(x => new { x.Status, x.Data });
        b.HasIndex(x => x.Data);
        b.Property(x => x.Observacao).HasMaxLength(500);
        b.Property(x => x.MotivoCancelamento).HasMaxLength(500);
        b.Property(x => x.Versao).IsRowVersion(); // xmin
        b.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.VendedorId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CanceladaPorId);
        b.HasOne<Domain.Financeiro.Caixa>().WithMany().HasForeignKey(x => x.CaixaId);
        b.HasMany(x => x.Itens).WithOne().HasForeignKey(i => i.VendaId);
        b.HasMany(x => x.Pagamentos).WithOne().HasForeignKey(p => p.VendaId);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Vendas_Valores",
                "\"Subtotal\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0 AND \"Desconto\" <= \"Subtotal\" " +
                "AND \"DescontoPix\" >= 0 AND \"DescontoPix\" <= \"Desconto\" AND \"Acrescimo\" >= 0 " +
                "AND \"Total\" = \"Subtotal\" - \"Desconto\" + \"Acrescimo\"");
            t.HasCheckConstraint("CK_Vendas_Cancelamento",
                "\"Status\" <> 2 OR (\"CanceladaEm\" IS NOT NULL AND \"MotivoCancelamento\" IS NOT NULL)");
        });
    }
}

internal sealed class VendaItemMapeamento : IEntityTypeConfiguration<VendaItem>
{
    public void Configure(EntityTypeBuilder<VendaItem> b)
    {
        b.ToTable("VendaItens", t => t.HasCheckConstraint("CK_VendaItens_Valores",
            "\"Quantidade\" > 0 AND \"PrecoUnitario\" >= 0 AND \"CustoUnitario\" >= 0 AND \"Desconto\" >= 0 AND \"Total\" >= 0"));
        b.HasOne(x => x.Produto).WithMany().HasForeignKey(x => x.ProdutoId);
    }
}

internal sealed class VendaPagamentoMapeamento : IEntityTypeConfiguration<VendaPagamento>
{
    public void Configure(EntityTypeBuilder<VendaPagamento> b)
    {
        b.Property(x => x.TaxaPercentual).HasPrecision(5, 2);
        b.ToTable("VendaPagamentos", t => t.HasCheckConstraint("CK_VendaPagamentos_Valores",
            "\"Valor\" > 0 AND \"Parcelas\" BETWEEN 1 AND 24 AND \"TaxaPercentual\" BETWEEN 0 AND 100 AND \"ValorTaxa\" >= 0 AND \"Troco\" >= 0"));
    }
}

internal sealed class CompraMapeamento : IEntityTypeConfiguration<Compra>
{
    public void Configure(EntityTypeBuilder<Compra> b)
    {
        b.Property(x => x.Numero).UseIdentityAlwaysColumn();
        b.HasIndex(x => x.Numero).IsUnique();
        b.HasIndex(x => new { x.Status, x.Data });
        b.Property(x => x.NumeroNotaFiscal).HasMaxLength(60);
        b.Property(x => x.Versao).IsRowVersion(); // xmin
        b.HasIndex(x => x.FornecedorId);
        b.Property(x => x.Observacao).HasMaxLength(500);
        b.Property(x => x.MotivoCancelamento).HasMaxLength(500);
        b.HasOne(x => x.Fornecedor).WithMany().HasForeignKey(x => x.FornecedorId);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CanceladaPorId);
        b.HasMany(x => x.Itens).WithOne().HasForeignKey(i => i.CompraId);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Compras_Total", "\"Total\" >= 0");
            t.HasCheckConstraint("CK_Compras_Cancelamento",
                "\"Status\" <> 2 OR (\"CanceladaEm\" IS NOT NULL AND \"MotivoCancelamento\" IS NOT NULL)");
        });
    }
}

internal sealed class CompraItemMapeamento : IEntityTypeConfiguration<CompraItem>
{
    public void Configure(EntityTypeBuilder<CompraItem> b)
    {
        b.ToTable("CompraItens", t => t.HasCheckConstraint("CK_CompraItens_Valores",
            "\"Quantidade\" > 0 AND \"CustoUnitario\" >= 0 AND \"Total\" >= 0"));
        b.HasOne(x => x.Produto).WithMany().HasForeignKey(x => x.ProdutoId);
    }
}

internal sealed class UsuarioMapeamento : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.Property(x => x.ComissaoPercentual).HasPrecision(5, 2);
        b.ToTable(t => t.HasCheckConstraint("CK_AspNetUsers_Comissao", "\"ComissaoPercentual\" BETWEEN 0 AND 100"));
    }
}
