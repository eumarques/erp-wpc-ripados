namespace WpcErp.Domain.Comum;

/// <summary>Base de todas as entidades: chave Guid v7 (ordenável) e datas de auditoria em UTC.</summary>
public abstract class Entidade
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CriadoEm { get; set; }
    public Guid? CriadoPorId { get; set; }
    public DateTime? AtualizadoEm { get; set; }
    public Guid? AtualizadoPorId { get; set; }
}

public sealed class Endereco
{
    public string? Cep { get; set; }
    public string? Logradouro { get; set; }
    public string? Numero { get; set; }
    public string? Complemento { get; set; }
    public string? Bairro { get; set; }
    public string? Cidade { get; set; }
    public string? Uf { get; set; }
}

public enum FormaPagamento { Pix = 1, Dinheiro = 2, Debito = 3, Credito = 4 }
