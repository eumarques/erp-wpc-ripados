using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WpcErp.Domain.Sistema;

namespace WpcErp.Infrastructure.Persistencia.Mapeamentos;

internal sealed class ConfiguracaoMapeamento : IEntityTypeConfiguration<Configuracao>
{
    public void Configure(EntityTypeBuilder<Configuracao> b)
    {
        b.ToTable("Configuracoes");
        b.HasKey(x => x.Chave);
        b.Property(x => x.Chave).HasMaxLength(100);
        b.Property(x => x.Valor).HasMaxLength(500);
        b.Property(x => x.Descricao).HasMaxLength(300);
        b.HasData(
            new Configuracao { Chave = ChavesConfiguracao.DescontoPixPercentual, Valor = "5.00",
                Descricao = "Desconto (%) aplicado a pagamentos integralmente em PIX" },
            new Configuracao { Chave = ChavesConfiguracao.DescontoMaximoVendedorPercentual, Valor = "10.00",
                Descricao = "Desconto máximo (%) que um vendedor pode conceder sem autorização" },
            new Configuracao { Chave = ChavesConfiguracao.MaximoParcelasCredito, Valor = "12",
                Descricao = "Número máximo de parcelas no cartão de crédito" },
            new Configuracao { Chave = ChavesConfiguracao.NomeEmpresa, Valor = "WPC Ripados",
                Descricao = "Nome exibido no comprovante" },
            new Configuracao { Chave = ChavesConfiguracao.DocumentoEmpresa, Valor = "",
                Descricao = "CNPJ exibido no comprovante" });
    }
}

internal sealed class LogAuditoriaMapeamento : IEntityTypeConfiguration<LogAuditoria>
{
    public void Configure(EntityTypeBuilder<LogAuditoria> b)
    {
        b.ToTable("LogsAuditoria");
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.Property(x => x.UsuarioNome).HasMaxLength(150);
        b.Property(x => x.Acao).HasMaxLength(100);
        b.Property(x => x.Entidade).HasMaxLength(100);
        b.Property(x => x.EntidadeId).HasMaxLength(100);
        b.Property(x => x.ValoresAnteriores).HasColumnType("jsonb");
        b.Property(x => x.ValoresNovos).HasColumnType("jsonb");
        b.Property(x => x.Ip).HasMaxLength(45);
        b.HasIndex(x => x.Data);
        b.HasIndex(x => new { x.Entidade, x.EntidadeId });
    }
}
