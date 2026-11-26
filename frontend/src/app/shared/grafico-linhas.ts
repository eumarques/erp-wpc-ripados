import { Component, ElementRef, OnDestroy, afterNextRender, effect, inject, input, viewChild } from '@angular/core';
import {
  CategoryScale, Chart, Filler, Legend, LineController, LineElement, LinearScale, PointElement, Tooltip,
} from 'chart.js';
import { TemaService } from '../core/tema.service';

Chart.register(LineController, LineElement, PointElement, LinearScale, CategoryScale, Tooltip, Legend, Filler);

export interface SerieGrafico { nome: string; valores: number[]; cor: '--serie-1' | '--serie-2'; }

const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const moedaCompacta = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL', notation: 'compact', maximumFractionDigits: 1 });

/**
 * Linhas no tempo com um único eixo em R$ (sem eixo duplo). Marcas finas (2px), pontos só no hover,
 * tooltip com cruzamento por índice, grade horizontal discreta. Cores lidas dos tokens do tema.
 */
@Component({
  selector: 'app-grafico-linhas',
  template: `<div class="area"><canvas #canvas role="img" [attr.aria-label]="descricao()"></canvas></div>`,
  styles: `:host { display: block; } .area { position: relative; height: 280px; }`,
})
export class GraficoLinhas implements OnDestroy {
  readonly rotulos = input.required<string[]>();
  readonly series = input.required<SerieGrafico[]>();
  readonly descricao = input('Gráfico de linhas');

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly tema = inject(TemaService);
  private grafico?: Chart;
  private readonly mediaEscuro = window.matchMedia('(prefers-color-scheme: dark)');
  private readonly aoMudarSistema = () => this.desenhar();

  constructor() {
    afterNextRender(() => this.desenhar());
    effect(() => { this.rotulos(); this.series(); this.tema.tema(); queueMicrotask(() => this.desenhar()); });
    this.mediaEscuro.addEventListener('change', this.aoMudarSistema);
  }

  ngOnDestroy(): void {
    this.mediaEscuro.removeEventListener('change', this.aoMudarSistema);
    this.grafico?.destroy();
  }

  private cor(token: string): string {
    return getComputedStyle(this.host.nativeElement).getPropertyValue(token).trim() || '#888';
  }

  private desenhar(): void {
    const el = this.canvas()?.nativeElement;
    if (!el) return;
    const texto = this.cor('--grafico-texto');
    const grade = this.cor('--grafico-grade');
    const datasets = this.series().map(s => ({
      label: s.nome, data: s.valores, borderColor: this.cor(s.cor), backgroundColor: this.cor(s.cor),
      // Dados diários discretos: segmentos retos (sem suavização que "invente" valores entre dias)
      // e ponto em cada dia quando a série é curta.
      borderWidth: 2, tension: 0, pointRadius: this.rotulos().length <= 31 ? 3 : 0, pointHoverRadius: 5, pointHitRadius: 12,
      pointHoverBorderWidth: 2, pointHoverBorderColor: getComputedStyle(document.body).backgroundColor,
    }));

    this.grafico?.destroy();
    this.grafico = new Chart(el, {
      type: 'line',
      data: { labels: this.rotulos(), datasets },
      options: {
        responsive: true, maintainAspectRatio: false, animation: matchMedia('(prefers-reduced-motion: reduce)').matches ? false : { duration: 250 },
        interaction: { mode: 'index', intersect: false },
        plugins: {
          legend: { position: 'top', align: 'start', labels: { color: texto, usePointStyle: true, pointStyle: 'line', boxWidth: 18, font: { family: 'Inter Variable', size: 12 } } },
          tooltip: {
            backgroundColor: 'rgba(20,28,25,0.94)', padding: 10, titleFont: { family: 'Inter Variable', weight: 600 },
            bodyFont: { family: 'Inter Variable' }, boxPadding: 4, usePointStyle: true,
            callbacks: { label: c => ` ${c.dataset.label}: ${moeda.format(c.parsed.y ?? 0)}` },
          },
        },
        scales: {
          x: { grid: { display: false }, border: { color: grade }, ticks: { color: texto, maxRotation: 0, autoSkip: true, maxTicksLimit: 10, font: { size: 11 } } },
          y: { beginAtZero: true, grid: { color: grade }, border: { display: false },
            ticks: { color: texto, maxTicksLimit: 6, font: { size: 11 }, callback: v => moedaCompacta.format(Number(v)) } },
        },
      },
    });
  }
}
