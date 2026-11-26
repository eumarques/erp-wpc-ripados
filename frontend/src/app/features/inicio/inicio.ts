import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { dataIso } from '../../core/http/pagina';
import { MENU } from '../../layout/shell/shell';
import { ProdutosService } from '../produtos/produtos.service';
import { VendasService } from '../vendas/vendas.service';

interface Indicadores { vendas: number; faturamento: number; ticketMedio: number; }

/**
 * Página inicial: indicadores do dia calculados a partir das vendas reais e atalhos para os módulos
 * liberados. O dashboard completo (gráficos, períodos, lucro) chega na etapa 8.
 */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, MatButtonModule, MatIconModule, CurrencyPipe, DecimalPipe],
  templateUrl: './inicio.html',
  styleUrl: './inicio.scss',
})
export class Inicio implements OnInit {
  private readonly vendas = inject(VendasService);
  private readonly produtos = inject(ProdutosService);
  protected readonly sessao = inject(SessaoService);

  protected readonly podeVendas = this.sessao.pode(Permissao.VendasVisualizar);
  protected readonly podeProdutos = this.sessao.pode(Permissao.ProdutosVisualizar);
  protected readonly podePdv = this.sessao.pode(Permissao.VendasRealizar);

  protected readonly hoje = signal<Indicadores | null>(null);
  protected readonly estoqueBaixo = signal<number | null>(null);

  protected readonly primeiroNome = computed(() => this.sessao.sessao()?.nome?.split(' ')[0] ?? '');
  protected readonly saudacao = computed(() => {
    const h = new Date().getHours();
    return h < 12 ? 'Bom dia' : h < 18 ? 'Boa tarde' : 'Boa noite';
  });
  protected readonly secoes = computed(() => {
    this.sessao.sessao();
    return MENU.map(s => ({ ...s, itens: s.itens.filter(i => !i.permissao || this.sessao.pode(i.permissao)) }))
      .filter(s => s.itens.length > 0);
  });

  async ngOnInit(): Promise<void> {
    await Promise.all([this.carregarVendasDoDia(), this.carregarEstoqueBaixo()]);
  }

  private async carregarVendasDoDia(): Promise<void> {
    if (!this.podeVendas) return;
    const dia = dataIso(new Date());
    let pagina = 1, quantidade = 0, faturamento = 0;
    try {
      // Soma todas as páginas do dia (vendas concluídas; canceladas não contam como receita).
      for (;;) {
        const r = await firstValueFrom(this.vendas.listar({ de: dia, ate: dia, status: 'Concluida', pagina, tamanho: 100 }));
        quantidade = r.total;
        faturamento += r.itens.reduce((s, v) => s + v.total, 0);
        if (pagina * r.tamanho >= r.total || pagina >= 20) break;
        pagina++;
      }
      this.hoje.set({ vendas: quantidade, faturamento, ticketMedio: quantidade ? faturamento / quantidade : 0 });
    } catch { /* indicador opcional */ }
  }

  private async carregarEstoqueBaixo(): Promise<void> {
    if (!this.podeProdutos) return;
    try {
      const r = await firstValueFrom(this.produtos.listar({ somenteAbaixoMinimo: true, ativo: true, tamanho: 1 }));
      this.estoqueBaixo.set(r.total);
    } catch { /* indicador opcional */ }
  }
}
