using System.ComponentModel.DataAnnotations;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Application.Cadastros;

public sealed record EnderecoDto(
    [MaxLength(9)] string? Cep = null,
    [MaxLength(150)] string? Logradouro = null,
    [MaxLength(20)] string? Numero = null,
    [MaxLength(100)] string? Complemento = null,
    [MaxLength(100)] string? Bairro = null,
    [MaxLength(100)] string? Cidade = null,
    [MaxLength(2)] string? Uf = null);

// ---------- Clientes ----------

public sealed record ClienteResumoDto(
    Guid Id, string Nome, TipoPessoa TipoPessoa, string? DocumentoMascarado, string? Telefone, string? Email,
    string? Cidade, string? Uf, bool Ativo);

public sealed record ClienteDto(
    Guid Id, string Nome, TipoPessoa TipoPessoa, string? Documento, string? Email, string? Telefone, EnderecoDto Endereco,
    string? Observacoes, DateTime? ConsentimentoLgpdEm, bool Ativo, DateTime CriadoEm, string? InscricaoEstadual = null);

public sealed record SalvarClienteRequest(
    [Required(ErrorMessage = "Informe o nome."), MaxLength(150)] string Nome,
    TipoPessoa TipoPessoa = TipoPessoa.Fisica,
    [MaxLength(20)] string? Documento = null,
    [EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(150)] string? Email = null,
    [MaxLength(20)] string? Telefone = null,
    EnderecoDto? Endereco = null,
    [MaxLength(1000)] string? Observacoes = null,
    /// <summary>Cliente autorizou o tratamento dos dados para fins comerciais.</summary>
    bool ConsentimentoLgpd = false,
    bool Ativo = true,
    /// <summary>Só pessoa jurídica: dígitos (com ou sem pontuação) ou "ISENTO".</summary>
    [MaxLength(20)] string? InscricaoEstadual = null);

public sealed record FiltroCadastro(string? Busca = null, bool? Ativo = true, int Pagina = 1, int Tamanho = 25);

// ---------- Fornecedores ----------

public sealed record FornecedorResumoDto(
    Guid Id, string RazaoSocial, string? NomeFantasia, string? Documento, string? Telefone, string? Email,
    string? Cidade, string? Uf, bool Ativo);

public sealed record FornecedorDto(
    Guid Id, string RazaoSocial, string? NomeFantasia, string? Documento, string? Email, string? Telefone,
    EnderecoDto Endereco, string? Observacoes, bool Ativo);

public sealed record SalvarFornecedorRequest(
    [Required(ErrorMessage = "Informe a razão social."), MaxLength(150)] string RazaoSocial,
    [MaxLength(150)] string? NomeFantasia = null,
    [MaxLength(20)] string? Documento = null,
    [EmailAddress(ErrorMessage = "E-mail inválido."), MaxLength(150)] string? Email = null,
    [MaxLength(20)] string? Telefone = null,
    EnderecoDto? Endereco = null,
    [MaxLength(1000)] string? Observacoes = null,
    bool Ativo = true);

/// <summary>Normalização comum de contato e endereço.</summary>
public static class NormalizacaoCadastro
{
    private static readonly HashSet<string> Ufs =
    [
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA", "PB", "PR", "PE",
        "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO",
    ];

    public static string? Texto(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    public static string? Telefone(string? v)
    {
        var d = DocumentoFiscal.SomenteDigitos(v);
        if (d.Length == 0) return null;
        if (d.Length is < 10 or > 11) throw new RegraNegocioException("Telefone deve ter DDD + número (10 ou 11 dígitos).");
        return d;
    }

    /// <summary>Inscrição Estadual: só para pessoa jurídica; "ISENTO" ou 2 a 14 dígitos.</summary>
    public static string? InscricaoEstadual(string? v, TipoPessoa tipo)
    {
        var texto = Texto(v)?.ToUpperInvariant();
        if (texto is null) return null;
        if (tipo != TipoPessoa.Juridica) throw new RegraNegocioException("Inscrição Estadual só se aplica a pessoa jurídica.");
        if (texto == "ISENTO") return texto;
        var d = DocumentoFiscal.SomenteDigitos(texto);
        if (d.Length is < 2 or > 14 || d.Length != texto.Count(char.IsLetterOrDigit))
            throw new RegraNegocioException("Inscrição Estadual inválida: use somente números ou ISENTO.");
        return d;
    }

    public static Endereco Endereco(EnderecoDto? e)
    {
        if (e is null) return new Endereco();
        var cep = DocumentoFiscal.SomenteDigitos(e.Cep);
        if (cep.Length is not (0 or 8)) throw new RegraNegocioException("CEP deve ter 8 dígitos.");
        var uf = Texto(e.Uf)?.ToUpperInvariant();
        if (uf is not null && !Ufs.Contains(uf)) throw new RegraNegocioException("UF inválida.");
        return new Endereco
        {
            Cep = cep.Length == 0 ? null : cep, Logradouro = Texto(e.Logradouro), Numero = Texto(e.Numero),
            Complemento = Texto(e.Complemento), Bairro = Texto(e.Bairro), Cidade = Texto(e.Cidade), Uf = uf,
        };
    }

    public static EnderecoDto Dto(Endereco e) => new(e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf);
}
