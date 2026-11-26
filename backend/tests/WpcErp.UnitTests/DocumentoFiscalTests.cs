using WpcErp.Domain.Comum;

namespace WpcErp.UnitTests;

public sealed class DocumentoFiscalTests
{
    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Normaliza_documentos_validos(string? entrada, string? esperado) =>
        Assert.Equal(esperado, DocumentoFiscal.Normalizar(entrada));

    [Theory]
    [InlineData("529.982.247-24")]   // dígito errado
    [InlineData("111.111.111-11")]   // repetido
    [InlineData("11.222.333/0001-80")]
    [InlineData("12345")]
    public void Rejeita_documentos_invalidos(string entrada) =>
        Assert.Throws<RegraNegocioException>(() => DocumentoFiscal.Normalizar(entrada));

    [Fact]
    public void Formata_e_mascara_cpf_mas_nao_cnpj()
    {
        Assert.Equal("529.982.247-25", DocumentoFiscal.Formatar("52998224725"));
        Assert.Equal("***.982.247-**", DocumentoFiscal.Mascarar("52998224725"));
        Assert.Equal("11.222.333/0001-81", DocumentoFiscal.Mascarar("11222333000181"));
        Assert.Null(DocumentoFiscal.Mascarar(null));
    }
}
