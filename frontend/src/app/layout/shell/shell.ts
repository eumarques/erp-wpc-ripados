import { Component, ElementRef, computed, inject, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { filter, map } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { Tema, TemaService } from '../../core/tema.service';

export interface ItemMenu { rotulo: string; icone: string; rota: string; permissao?: string; descricao: string; }
interface SecaoMenu { titulo: string; itens: ItemMenu[]; }

/**
 * Menu lateral agrupado por contexto de uso. Cada módulo entra aqui quando sua etapa é
 * implementada (sem itens que levem a telas inexistentes).
 */
export const MENU: SecaoMenu[] = [
  {
    titulo: 'Operação',
    itens: [
      { rotulo: 'PDV', icone: 'point_of_sale', rota: '/pdv', permissao: Permissao.VendasRealizar, descricao: 'Registrar vendas no balcão' },
      { rotulo: 'Vendas', icone: 'receipt_long', rota: '/vendas', permissao: Permissao.VendasVisualizar, descricao: 'Histórico, comprovantes e cancelamentos' },
    ],
  },
  {
    titulo: 'Cadastros',
    itens: [
      { rotulo: 'Produtos', icone: 'inventory_2', rota: '/produtos', permissao: Permissao.ProdutosVisualizar, descricao: 'Preços, categorias e estoque mínimo' },
      { rotulo: 'Estoque', icone: 'swap_vert', rota: '/estoque', permissao: Permissao.EstoqueVisualizar, descricao: 'Entradas, saídas e ajustes' },
    ],
  },
  {
    titulo: 'Administração',
    itens: [
      { rotulo: 'Usuários', icone: 'manage_accounts', rota: '/usuarios', permissao: Permissao.UsuariosGerenciar, descricao: 'Acessos e permissões' },
      { rotulo: 'Configurações', icone: 'settings', rota: '/configuracoes', permissao: Permissao.ConfiguracoesGerenciar, descricao: 'Desconto PIX, taxas e empresa' },
    ],
  },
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
  protected readonly temaServico = inject(TemaService);

  private readonly principal = viewChild.required<ElementRef<HTMLElement>>('principal');
  private readonly nav = viewChild.required(MatSidenav);

  protected readonly celular = toSignal(
    inject(BreakpointObserver).observe('(max-width: 959px)').pipe(map(r => r.matches)),
    { initialValue: false },
  );

  protected readonly menu = computed(() => {
    this.sessao.sessao(); // reavalia quando a sessão muda
    return MENU
      .map(s => ({ ...s, itens: s.itens.filter(i => !i.permissao || this.sessao.pode(i.permissao)) }))
      .filter(s => s.itens.length > 0);
  });

  protected readonly iniciais = computed(() =>
    (this.sessao.sessao()?.nome ?? '?').split(' ').filter(Boolean).slice(0, 2).map(p => p[0]).join('').toUpperCase());

  protected readonly opcoesTema: { valor: Tema; rotulo: string; icone: string }[] = [
    { valor: 'sistema', rotulo: 'Tema do sistema', icone: 'contrast' },
    { valor: 'claro', rotulo: 'Tema claro', icone: 'light_mode' },
    { valor: 'escuro', rotulo: 'Tema escuro', icone: 'dark_mode' },
  ];

  constructor() {
    // Após navegar, o foco vai para o conteúdo (leitores de tela anunciam a nova página).
    this.router.events.pipe(filter(e => e instanceof NavigationEnd), takeUntilDestroyed()).subscribe(() => {
      if (this.celular()) this.nav().close();
      setTimeout(() => this.principal().nativeElement.focus({ preventScroll: true }));
    });
  }

  protected pularParaConteudo(e: Event): void {
    e.preventDefault();
    this.principal().nativeElement.focus();
  }

  protected async sair(): Promise<void> {
    await this.sessao.logout();
    await this.router.navigateByUrl('/login');
  }
}
