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
    path: '',
    canActivate: [autenticadoGuard],
    loadComponent: () => import('./layout/shell/shell').then(m => m.Shell),
    children: [
      { path: '', pathMatch: 'full', loadComponent: () => import('./features/inicio/inicio').then(m => m.Inicio) },
      {
        path: 'produtos',
        canActivate: [permissaoGuard(Permissao.ProdutosVisualizar)],
        loadComponent: () => import('./features/produtos/produtos-lista').then(m => m.ProdutosLista),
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
        path: 'conta/senha',
        loadComponent: () => import('./features/auth/trocar-senha/trocar-senha').then(m => m.TrocarSenha),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
