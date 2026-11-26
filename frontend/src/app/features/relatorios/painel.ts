import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { GraficoLinhas, SerieGrafico } from '../../shared/grafico-linhas';
import { Dashboard, ItemRanking, RelatoriosService, variacao } from './relatorios.service';

type Periodo = '7' | '30' | 'mes' | 'anterior';

@Component({
  selector: 'app-painel',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressBarModule, GraficoLinhas],
  templateUrl: './painel.html',
  styleUrl: './painel.scss',
})
export class Painel implements OnInit {
  private readonly servico = inject(RelatoriosService);
  private readonly snack = inject(MatSnackBar);

  protected readonly d = signal<Dashboard | null>(null);
  protected readonly carregando = signal(true);
  protected readonly verTabela = signal(false);
  protected periodo: Periodo = '30';

  protected readonly rotulos = computed(() => (this.d()?.serie ?? []).map(p => {
    const [, m, dia] = p.dia.split('-');
    return `${dia}/${m}`;
  }));
  protected readonly series = computed<SerieGrafico[]>(() => [
    { nome: 'Faturamento', valores: (this.d()?.serie ?? []).map(p => p.faturamento), cor: '--serie-1' },
    { nome: 'Lucro bruto', valores: (this.d()?.serie ?? []).map(p => p.lucroBruto), cor: '--serie-2' },
  ]);
  protected readonly descricaoGrafico = computed(() => {
    const d = this.d();
    if (!d) return '';
    const melhor = [...d.serie].sort((a, b) => b.faturamento - a.faturamento)[0];
    return `Faturamento e lucro bruto por dia. Total ${d.atual.faturamento.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })}`
      + (melhor && melhor.faturamento > 0 ? `; melhor dia ${melhor.dia.split('-').reverse().join('/')}.` : '.');
  });

  async ngOnInit(): Promise<void> { await this.escolher('30'); }

  protected async escolher(p: Periodo): Promise<void> {
    this.periodo = p;
    const hoje = new Date();
    let de: Date, ate: Date = hoje;
    if (p === '7') de = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() - 6);
    else if (p === '30') de = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() - 29);
    else if (p === 'mes') de = new Date(hoje.getFullYear(), hoje.getMonth(), 1);
    else { de = new Date(hoje.getFullYear(), hoje.getMonth() - 1, 1); ate = new Date(hoje.getFullYear(), hoje.getMonth(), 0); }
    this.carregando.set(true);
    try {
      this.d.set(await firstValueFrom(this.servico.dashboard(dataIso(de)!, dataIso(ate)!)));
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }

  protected delta(atual: number, anterior: number): number | null { return variacao(atual, anterior); }
  protected largura(item: ItemRanking, lista: ItemRanking[]): number {
    const max = Math.max(...lista.map(i => i.valor), 0);
    return max > 0 ? Math.max(2, (item.valor / max) * 100) : 0;
  }
}
