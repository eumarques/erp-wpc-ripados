import { Routes } from '@angular/router';
import { autenticadoGuard, pendenciaGuard, permissaoGuard } from './core/auth/guards';
import { Permissao } from './core/auth/permissoes';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login/login').then(m => m.Login) },
  {
    path: 'conta/trocar-senha',
    canActivate: [pendenciaGuard],
    loadComponent: () => import('./features/auth/trocar-senha/trocar-senha').then(m => m.TrocarSenha),
  },
  {
    path: 'conta/configurar-2fa',
    canActivate: [pendenciaGuard],
    loadComponent: () => import('./features/auth/configurar-2fa/configurar-2fa').then(m => m.Configurar2fa),
  },
  {
    path: 'comprovante/:id',
    canActivate: [autenticadoGuard, permissaoGuard(Permissao.VendasRealizar)],
    loadComponent: () => import('./features/vendas/comprovante').then(m => m.Comprovante),
  },
  {
    path: '',
    canActivate: [autenticadoGuard],
    loadComponent: () => import('./layout/shell/shell').then(m => m.Shell),
    children: [
      { path: '', pathMatch: 'full', loadComponent: () => import('./features/inicio/inicio').then(m => m.Inicio) },
      {
        path: 'pdv',
        canActivate: [permissaoGuard(Permissao.VendasRealizar)],
        loadComponent: () => import('./features/vendas/pdv/pdv').then(m => m.Pdv),
      },
      {
        path: 'orcamento',
        canActivate: [permissaoGuard(Permissao.VendasRealizar)],
        loadComponent: () => import('./features/orcamento/orcamento').then(m => m.Orcamento),
      },
      {
        path: 'frete',
        canActivate: [permissaoGuard(Permissao.VendasRealizar)],
        loadComponent: () => import('./features/frete/frete').then(m => m.Frete),
      },
      {
        path: 'vendas',
        canActivate: [permissaoGuard(Permissao.VendasVisualizar)],
        loadComponent: () => import('./features/vendas/vendas-lista').then(m => m.VendasLista),
      },
      {
        path: 'configuracoes',
        canActivate: [permissaoGuard(Permissao.ConfiguracoesGerenciar)],
        loadComponent: () => import('./features/configuracoes/configuracoes').then(m => m.Configuracoes),
      },
      {
        path: 'produtos',
        canActivate: [permissaoGuard(Permissao.ProdutosVisualizar)],
        loadComponent: () => import('./features/produtos/produtos-lista').then(m => m.ProdutosLista),
      },
      {
        path: 'compras',
        canActivate: [permissaoGuard(Permissao.ComprasGerenciar)],
        loadComponent: () => import('./features/compras/compras-lista').then(m => m.ComprasLista),
      },
      {
        path: 'compras/nova',
        canActivate: [permissaoGuard(Permissao.ComprasGerenciar)],
        loadComponent: () => import('./features/compras/nova-compra').then(m => m.NovaCompra),
      },
      {
        path: 'painel',
        canActivate: [permissaoGuard(Permissao.RelatoriosVisualizar)],
        loadComponent: () => import('./features/relatorios/painel').then(m => m.Painel),
      },
      {
        path: 'relatorios',
        canActivate: [permissaoGuard(Permissao.RelatoriosVisualizar)],
        loadComponent: () => import('./features/relatorios/relatorios').then(m => m.Relatorios),
      },
      {
        path: 'caixa',
        canActivate: [permissaoGuard(Permissao.CaixaOperar)],
        loadComponent: () => import('./features/financeiro/caixa').then(m => m.CaixaPagina),
      },
      {
        path: 'financeiro/contas-pagar', data: { tipo: 'pagar' },
        canActivate: [permissaoGuard(Permissao.FinanceiroVisualizar)],
        loadComponent: () => import('./features/financeiro/contas').then(m => m.Contas),
      },
      {
        path: 'financeiro/contas-receber', data: { tipo: 'receber' },
        canActivate: [permissaoGuard(Permissao.FinanceiroVisualizar)],
        loadComponent: () => import('./features/financeiro/contas').then(m => m.Contas),
      },
      {
        path: 'financeiro/fluxo',
        canActivate: [permissaoGuard(Permissao.FinanceiroVisualizar)],
        loadComponent: () => import('./features/financeiro/fluxo-caixa').then(m => m.FluxoCaixa),
      },
      {
        path: 'financeiro/resultado',
        canActivate: [permissaoGuard(Permissao.FinanceiroVisualizar)],
        loadComponent: () => import('./features/financeiro/resultado').then(m => m.ResultadoPagina),
      },
      {
        path: 'clientes',
        canActivate: [permissaoGuard(Permissao.ClientesVisualizar)],
        loadComponent: () => import('./features/cadastros/clientes-lista').then(m => m.ClientesLista),
      },
      {
        path: 'fornecedores',
        canActivate: [permissaoGuard(Permissao.FornecedoresGerenciar)],
        loadComponent: () => import('./features/cadastros/fornecedores-lista').then(m => m.FornecedoresLista),
      },
      {
        path: 'estoque',
        canActivate: [permissaoGuard(Permissao.EstoqueVisualizar)],
        loadComponent: () => import('./features/estoque/movimentacoes').then(m => m.Movimentacoes),
      },
      {
        path: 'usuarios',
        canActivate: [permissaoGuard(Permissao.UsuariosGerenciar)],
        loadComponent: () => import('./features/usuarios/usuarios-lista').then(m => m.UsuariosLista),
      },
      {
        path: 'auditoria',
        canActivate: [permissaoGuard(Permissao.AuditoriaVisualizar)],
        loadComponent: () => import('./features/auditoria/auditoria').then(m => m.Auditoria),
      },
      {
        path: 'vendedores',
        canActivate: [permissaoGuard(Permissao.UsuariosGerenciar)],
        loadComponent: () => import('./features/usuarios/vendedores').then(m => m.Vendedores),
      },
      {
        path: 'conta/senha',
        loadComponent: () => import('./features/auth/trocar-senha/trocar-senha').then(m => m.TrocarSenha),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
