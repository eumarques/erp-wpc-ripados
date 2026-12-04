using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Infrastructure.Persistencia.Mapeamentos;

internal sealed class CategoriaMapeamento : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> b)
    {
        b.Property(x => x.Nome).HasMaxLength(100);
        b.HasIndex(x => x.Nome).IsUnique();
    }
}

internal sealed class ProdutoMapeamento : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> b)
    {
        b.Property(x => x.Sku).HasMaxLength(50);
        b.Property(x => x.CodigoCor).HasMaxLength(50);
        b.Property(x => x.Nome).HasMaxLength(150);
        b.HasIndex(x => x.Sku).IsUnique();
        b.HasIndex(x => x.Nome);
        b.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId);
        b.Property(x => x.Versao).IsRowVersion(); // xmin
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Produtos_Custo", "\"CustoAquisicao\" >= 0");
            t.HasCheckConstraint("CK_Produtos_UnidadesPorCaixa", "\"UnidadesPorCaixa\" IS NULL OR \"UnidadesPorCaixa\" > 0");
            t.HasCheckConstraint("CK_Produtos_Preco", "\"PrecoVenda\" >= 0");
            t.HasCheckConstraint("CK_Produtos_EstoqueMinimo", "\"EstoqueMinimo\" >= 0");
        });
    }
}

internal sealed class ProdutoFotoMapeamento : IEntityTypeConfiguration<ProdutoFoto>
{
    public void Configure(EntityTypeBuilder<ProdutoFoto> b)
    {
        b.HasKey(x => x.ProdutoId);
        b.Property(x => x.TipoConteudo).HasMaxLength(20);
        b.HasOne<Produto>().WithOne().HasForeignKey<ProdutoFoto>(x => x.ProdutoId); // produtos não são excluídos, só inativados
    }
}

internal sealed class ClienteMapeamento : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.Property(x => x.Nome).HasMaxLength(150);
        b.Property(x => x.Documento).HasMaxLength(14);
        b.Property(x => x.InscricaoEstadual).HasMaxLength(14);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Telefone).HasMaxLength(20);
        b.Property(x => x.Observacoes).HasMaxLength(1000);
        b.HasIndex(x => x.Documento).IsUnique().HasFilter("\"Documento\" IS NOT NULL");
        b.HasIndex(x => x.Nome);
        b.OwnsOne(x => x.Endereco, EnderecoMapeamento.Configurar);
    }
}

internal sealed class FornecedorMapeamento : IEntityTypeConfiguration<Fornecedor>
{
    public void Configure(EntityTypeBuilder<Fornecedor> b)
    {
        b.Property(x => x.RazaoSocial).HasMaxLength(150);
        b.Property(x => x.NomeFantasia).HasMaxLength(150);
        b.Property(x => x.Documento).HasMaxLength(14);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Telefone).HasMaxLength(20);
        b.Property(x => x.Observacoes).HasMaxLength(1000);
        b.HasIndex(x => x.Documento).IsUnique().HasFilter("\"Documento\" IS NOT NULL");
        b.OwnsOne(x => x.Endereco, EnderecoMapeamento.Configurar);
    }
}

internal static class EnderecoMapeamento
{
    public static void Configurar<T>(OwnedNavigationBuilder<T, Endereco> e) where T : class
    {
        e.Property(x => x.Cep).HasMaxLength(8).HasColumnName("Cep");
        e.Property(x => x.Logradouro).HasMaxLength(150).HasColumnName("Logradouro");
        e.Property(x => x.Numero).HasMaxLength(20).HasColumnName("Numero");
        e.Property(x => x.Complemento).HasMaxLength(100).HasColumnName("Complemento");
        e.Property(x => x.Bairro).HasMaxLength(100).HasColumnName("Bairro");
        e.Property(x => x.Cidade).HasMaxLength(100).HasColumnName("Cidade");
        e.Property(x => x.Uf).HasMaxLength(2).IsFixedLength().HasColumnName("Uf");
    }
}
