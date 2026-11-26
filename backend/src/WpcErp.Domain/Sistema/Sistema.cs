namespace WpcErp.Domain.Sistema;

/// <summary>Parâmetros do negócio editáveis pelo administrador (nada fixo no código).</summary>
public sealed class Configuracao
{
    public required string Chave { get; set; }
    public required string Valor { get; set; }
    public required string Descricao { get; set; }
    public DateTime? AtualizadoEm { get; set; }
    public Guid? AtualizadoPorId { get; set; }
}

public static class ChavesConfiguracao
{
    public const string DescontoPixPercentual = "Vendas.DescontoPixPercentual";
    public const string DescontoMaximoVendedorPercentual = "Vendas.DescontoMaximoVendedorPercentual";
    public const string MaximoParcelasCredito = "Vendas.MaximoParcelasCredito";
    public const string NomeEmpresa = "Empresa.Nome";
    public const string DocumentoEmpresa = "Empresa.Documento";
}

/// <summary>Registro imutável de ações sensíveis.</summary>
public sealed class LogAuditoria
{
    public long Id { get; set; }
    public DateTime Data { get; set; }
    public Guid? UsuarioId { get; set; }
    public string? UsuarioNome { get; set; }
    public required string Acao { get; set; }
    public required string Entidade { get; set; }
    public string? EntidadeId { get; set; }
    /// <summary>JSON com valores anteriores/novos (sem dados sensíveis).</summary>
    public string? ValoresAnteriores { get; set; }
    public string? ValoresNovos { get; set; }
    public string? Ip { get; set; }
}

/// <summary>Catálogo de permissões "Modulo.Operacao". Gravadas como claims do Identity.</summary>
public static class Permissoes
{
    public const string TipoClaim = "permissao";

    public const string ProdutosVisualizar = "Produtos.Visualizar";
    public const string ProdutosGerenciar = "Produtos.Gerenciar";
    public const string EstoqueVisualizar = "Estoque.Visualizar";
    public const string EstoqueAjustar = "Estoque.Ajustar";
    public const string EstoquePermitirNegativo = "Estoque.PermitirNegativo";
    public const string VendasRealizar = "Vendas.Realizar";
    public const string VendasVisualizar = "Vendas.Visualizar";
    public const string VendasCancelar = "Vendas.Cancelar";
    public const string VendasDescontoAcimaLimite = "Vendas.DescontoAcimaLimite";
    public const string ClientesVisualizar = "Clientes.Visualizar";
    public const string ClientesGerenciar = "Clientes.Gerenciar";
    /// <summary>LGPD: anonimizar dados pessoais (irreversível).</summary>
    public const string ClientesAnonimizar = "Clientes.Anonimizar";
    public const string FornecedoresGerenciar = "Fornecedores.Gerenciar";
    public const string ComprasGerenciar = "Compras.Gerenciar";
    public const string ComprasCancelar = "Compras.Cancelar";
    public const string CaixaOperar = "Caixa.Operar";
    public const string FinanceiroVisualizar = "Financeiro.Visualizar";
    public const string FinanceiroGerenciar = "Financeiro.Gerenciar";
    public const string RelatoriosVisualizar = "Relatorios.Visualizar";
    public const string UsuariosGerenciar = "Usuarios.Gerenciar";
    public const string ConfiguracoesGerenciar = "Configuracoes.Gerenciar";
    public const string AuditoriaVisualizar = "Auditoria.Visualizar";

    public static readonly IReadOnlyList<string> Todas =
    [
        ProdutosVisualizar, ProdutosGerenciar, EstoqueVisualizar, EstoqueAjustar, EstoquePermitirNegativo,
        VendasRealizar, VendasVisualizar, VendasCancelar, VendasDescontoAcimaLimite,
        ClientesVisualizar, ClientesGerenciar, ClientesAnonimizar, FornecedoresGerenciar, ComprasGerenciar, ComprasCancelar,
        CaixaOperar, FinanceiroVisualizar, FinanceiroGerenciar, RelatoriosVisualizar,
        UsuariosGerenciar, ConfiguracoesGerenciar, AuditoriaVisualizar,
    ];

    /// <summary>Padrão do perfil Vendedor (menor privilégio). Admin recebe todas.</summary>
    public static readonly IReadOnlyList<string> PadraoVendedor =
    [
        ProdutosVisualizar, EstoqueVisualizar, VendasRealizar, VendasVisualizar,
        ClientesVisualizar, ClientesGerenciar, CaixaOperar,
    ];
}

public static class Perfis
{
    public const string Administrador = "Administrador";
    public const string Vendedor = "Vendedor";
}
