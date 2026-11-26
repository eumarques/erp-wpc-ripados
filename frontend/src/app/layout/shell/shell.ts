import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { map } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';

interface ItemMenu { rotulo: string; icone: string; rota: string; permissao?: string; }

/**
 * Menu lateral. Cada módulo é adicionado aqui quando sua etapa é implementada
 * (sem itens que levem a telas inexistentes).
 */
const MENU: ItemMenu[] = [
  { rotulo: 'Início', icone: 'home', rota: '/' },
  { rotulo: 'Produtos', icone: 'inventory_2', rota: '/produtos', permissao: Permissao.ProdutosVisualizar },
  { rotulo: 'Estoque', icone: 'swap_vert', rota: '/estoque', permissao: Permissao.EstoqueVisualizar },
  { rotulo: 'Usuários', icone: 'manage_accounts', rota: '/usuarios', permissao: Permissao.UsuariosGerenciar },
];

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet, RouterLink, RouterLinkActive, MatButtonModule, MatDividerModule, MatIconModule,
    MatListModule, MatMenuModule, MatSidenavModule, MatToolbarModule,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly router = inject(Router);
  protected readonly sessao = inject(SessaoService);

  protected readonly celular = toSignal(
    inject(BreakpointObserver).observe('(max-width: 959px)').pipe(map(r => r.matches)),
    { initialValue: false },
  );

  protected readonly menu = computed(() => {
    this.sessao.sessao(); // reavalia quando a sessão muda
    return MENU.filter(i => !i.permissao || this.sessao.pode(i.permissao));
  });

  protected readonly iniciais = computed(() =>
    (this.sessao.sessao()?.nome ?? '?').split(' ').filter(Boolean).slice(0, 2).map(p => p[0]).join('').toUpperCase());

  protected async sair(): Promise<void> {
    await this.sessao.logout();
    await this.router.navigateByUrl('/login');
  }
}
