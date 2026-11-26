namespace WpcErp.Domain.Financeiro;

/// <summary>Categorias criadas pela migration inicial; usadas pelos lançamentos automáticos.</summary>
public static class CategoriasFinanceirasPadrao
{
    public static readonly Guid Vendas = new("0193a000-0000-7000-8000-000000000001");
    public static readonly Guid OutrasReceitas = new("0193a000-0000-7000-8000-000000000002");
    public static readonly Guid TaxasCartao = new("0193a000-0000-7000-8000-000000000101");
    public static readonly Guid ComprasMercadorias = new("0193a000-0000-7000-8000-000000000102");
    public static readonly Guid Aluguel = new("0193a000-0000-7000-8000-000000000103");
    public static readonly Guid ContasConsumo = new("0193a000-0000-7000-8000-000000000104");
    public static readonly Guid Salarios = new("0193a000-0000-7000-8000-000000000105");
    public static readonly Guid Impostos = new("0193a000-0000-7000-8000-000000000106");
    public static readonly Guid OutrasDespesas = new("0193a000-0000-7000-8000-000000000107");
    public static readonly Guid TransferenciasCaixa = new("0193a000-0000-7000-8000-000000000201");
}
