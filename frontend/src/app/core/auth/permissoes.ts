/** Espelho do catálogo do backend (Domain/Sistema/Sistema.cs). */
export const Permissao = {
  ProdutosVisualizar: 'Produtos.Visualizar',
  ProdutosGerenciar: 'Produtos.Gerenciar',
  EstoqueVisualizar: 'Estoque.Visualizar',
  EstoqueAjustar: 'Estoque.Ajustar',
  EstoquePermitirNegativo: 'Estoque.PermitirNegativo',
  VendasRealizar: 'Vendas.Realizar',
  VendasVisualizar: 'Vendas.Visualizar',
  VendasCancelar: 'Vendas.Cancelar',
  VendasDescontoAcimaLimite: 'Vendas.DescontoAcimaLimite',
  ClientesVisualizar: 'Clientes.Visualizar',
  ClientesGerenciar: 'Clientes.Gerenciar',
  ClientesAnonimizar: 'Clientes.Anonimizar',
  FornecedoresGerenciar: 'Fornecedores.Gerenciar',
  ComprasGerenciar: 'Compras.Gerenciar',
  ComprasCancelar: 'Compras.Cancelar',
  CaixaOperar: 'Caixa.Operar',
  FinanceiroVisualizar: 'Financeiro.Visualizar',
  FinanceiroGerenciar: 'Financeiro.Gerenciar',
  RelatoriosVisualizar: 'Relatorios.Visualizar',
  UsuariosGerenciar: 'Usuarios.Gerenciar',
  ConfiguracoesGerenciar: 'Configuracoes.Gerenciar',
  AuditoriaVisualizar: 'Auditoria.Visualizar',
} as const;

export type Permissao = (typeof Permissao)[keyof typeof Permissao];

const modulos: Record<string, string> = {
  Produtos: 'Produtos', Estoque: 'Estoque', Vendas: 'Vendas', Clientes: 'Clientes',
  Fornecedores: 'Fornecedores', Compras: 'Compras', Caixa: 'Caixa', Financeiro: 'Financeiro',
  Relatorios: 'Relatórios', Usuarios: 'Usuários', Configuracoes: 'Configurações', Auditoria: 'Auditoria',
};

const operacoes: Record<string, string> = {
  'Produtos.Visualizar': 'Visualizar produtos',
  'Produtos.Gerenciar': 'Cadastrar e editar produtos',
  'Estoque.Visualizar': 'Visualizar estoque e movimentações',
  'Estoque.Ajustar': 'Fazer ajustes manuais',
  'Estoque.PermitirNegativo': 'Vender com estoque negativo',
  'Vendas.Realizar': 'Realizar vendas (PDV)',
  'Vendas.Visualizar': 'Consultar histórico de vendas',
  'Vendas.Cancelar': 'Cancelar vendas',
  'Vendas.DescontoAcimaLimite': 'Conceder desconto acima do limite',
  'Clientes.Visualizar': 'Visualizar clientes',
  'Clientes.Gerenciar': 'Cadastrar e editar clientes',
  'Clientes.Anonimizar': 'Anonimizar dados (LGPD)',
  'Fornecedores.Gerenciar': 'Cadastrar e editar fornecedores',
  'Compras.Gerenciar': 'Registrar compras',
  'Compras.Cancelar': 'Cancelar compras',
  'Caixa.Operar': 'Abrir e fechar caixa',
  'Financeiro.Visualizar': 'Visualizar financeiro',
  'Financeiro.Gerenciar': 'Lançar contas e despesas',
  'Relatorios.Visualizar': 'Ver relatórios e dashboard',
  'Usuarios.Gerenciar': 'Gerenciar usuários e permissões',
  'Configuracoes.Gerenciar': 'Alterar configurações do sistema',
  'Auditoria.Visualizar': 'Consultar logs de auditoria',
};

export interface GrupoPermissoes { modulo: string; permissoes: { valor: string; rotulo: string }[]; }

/** Agrupa as permissões por módulo, na ordem do catálogo, para exibição em formulários. */
export function agruparPermissoes(catalogo: readonly string[]): GrupoPermissoes[] {
  const grupos = new Map<string, GrupoPermissoes>();
  for (const valor of catalogo) {
    const chave = valor.split('.')[0];
    const modulo = modulos[chave] ?? chave;
    if (!grupos.has(modulo)) grupos.set(modulo, { modulo, permissoes: [] });
    grupos.get(modulo)!.permissoes.push({ valor, rotulo: operacoes[valor] ?? valor });
  }
  return [...grupos.values()];
}
