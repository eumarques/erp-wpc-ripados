import { Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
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
    titulo: 'Gestão',
    itens: [
      { rotulo: 'Painel', icone: 'insights', rota: '/painel', permissao: Permissao.RelatoriosVisualizar, descricao: 'Faturamento, lucro e rankings' },
      { rotulo: 'Relatórios', icone: 'summarize', rota: '/relatorios', permissao: Permissao.RelatoriosVisualizar, descricao: 'Exportação em planilha' },
    ],
  },
  {
    titulo: 'Operação',
    itens: [
      { rotulo: 'PDV', icone: 'point_of_sale', rota: '/pdv', permissao: Permissao.VendasRealizar, descricao: 'Registrar vendas no balcão' },
      { rotulo: 'Orçamento', icone: 'request_quote', rota: '/orcamento', permissao: Permissao.VendasRealizar, descricao: 'Calcular placas e presilhas para o cliente' },
      { rotulo: 'Frete', icone: 'local_shipping', rota: '/frete', permissao: Permissao.VendasRealizar, descricao: 'Cotação de frete para a transportadora' },
      { rotulo: 'Vendas', icone: 'receipt_long', rota: '/vendas', permissao: Permissao.VendasVisualizar, descricao: 'Histórico, comprovantes e cancelamentos' },
      { rotulo: 'Compras', icone: 'inventory', rota: '/compras', permissao: Permissao.ComprasGerenciar, descricao: 'Entrada de mercadorias e custos' },
    ],
  },
  {
    titulo: 'Cadastros',
    itens: [
      { rotulo: 'Produtos', icone: 'inventory_2', rota: '/produtos', permissao: Permissao.ProdutosVisualizar, descricao: 'Preços, categorias e estoque mínimo' },
      { rotulo: 'Estoque', icone: 'swap_vert', rota: '/estoque', permissao: Permissao.EstoqueVisualizar, descricao: 'Entradas, saídas e ajustes' },
      { rotulo: 'Clientes', icone: 'group', rota: '/clientes', permissao: Permissao.ClientesVisualizar, descricao: 'Cadastro, compras e dados LGPD' },
      { rotulo: 'Fornecedores', icone: 'local_shipping', rota: '/fornecedores', permissao: Permissao.FornecedoresGerenciar, descricao: 'Contatos e condições de compra' },
    ],
  },
  {
    titulo: 'Financeiro',
    itens: [
      { rotulo: 'Caixa', icone: 'savings', rota: '/caixa', permissao: Permissao.CaixaOperar, descricao: 'Abertura, sangria e fechamento' },
      { rotulo: 'Contas a pagar', icone: 'call_made', rota: '/financeiro/contas-pagar', permissao: Permissao.FinanceiroVisualizar, descricao: 'Fornecedores e despesas' },
      { rotulo: 'Contas a receber', icone: 'call_received', rota: '/financeiro/contas-receber', permissao: Permissao.FinanceiroVisualizar, descricao: 'Recebimentos pendentes' },
      { rotulo: 'Fluxo de caixa', icone: 'account_balance_wallet', rota: '/financeiro/fluxo', permissao: Permissao.FinanceiroVisualizar, descricao: 'Entradas e saídas realizadas' },
      { rotulo: 'Resultado', icone: 'monitoring', rota: '/financeiro/resultado', permissao: Permissao.FinanceiroVisualizar, descricao: 'Lucro bruto e líquido' },
    ],
  },
  {
    titulo: 'Administração',
    itens: [
      { rotulo: 'Vendedores', icone: 'badge', rota: '/vendedores', permissao: Permissao.UsuariosGerenciar, descricao: 'Logins, comissões e vendas por vendedor' },
      { rotulo: 'Usuários', icone: 'manage_accounts', rota: '/usuarios', permissao: Permissao.UsuariosGerenciar, descricao: 'Acessos e permissões' },
      { rotulo: 'Configurações', icone: 'settings', rota: '/configuracoes', permissao: Permissao.ConfiguracoesGerenciar, descricao: 'Desconto PIX, taxas e empresa' },
      { rotulo: 'Auditoria', icone: 'policy', rota: '/auditoria', permissao: Permissao.AuditoriaVisualizar, descricao: 'Histórico de alterações' },
    ],
  },
];

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet, RouterLink, RouterLinkActive, MatButtonModule, MatDividerModule, MatIconModule,
    MatMenuModule, MatSidenavModule,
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

  protected readonly hoje = ((t: string) => t.charAt(0).toUpperCase() + t.slice(1))(
    new Intl.DateTimeFormat('pt-BR', { weekday: 'long', day: '2-digit', month: 'long' }).format(new Date()));

  private readonly url = signal(this.router.url);

  /** Trilha "Seção › Página" exibida na barra superior. */
  protected readonly local = computed(() => {
    const caminho = this.url().split('?')[0];
    if (caminho === '/' || caminho === '') return { secao: '', titulo: 'Início' };
    if (caminho.startsWith('/conta')) return { secao: 'Minha conta', titulo: 'Alterar senha' };
    for (const s of MENU)
      for (const i of s.itens)
        if (caminho.startsWith(i.rota)) return { secao: s.titulo, titulo: i.rotulo };
    return { secao: '', titulo: '' };
  });

  constructor() {
    // Após navegar, o foco vai para o conteúdo (leitores de tela anunciam a nova página).
    this.router.events.pipe(filter(e => e instanceof NavigationEnd), takeUntilDestroyed()).subscribe(() => {
      this.url.set(this.router.url);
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
