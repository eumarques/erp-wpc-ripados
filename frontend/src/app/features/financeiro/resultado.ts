import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { FinanceiroService, Resultado } from './financeiro.service';

type Periodo = 'mes' | 'anterior' | 'ano' | 'personalizado';

/** Demonstrativo de resultado (DRE simplificado) com valores reais do período. */
@Component({
  selector: 'app-resultado',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule, MatButtonToggleModule, MatDatepickerModule, MatFormFieldModule, MatProgressBarModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div><h1>Resultado</h1><span class="subtitulo">Lucro bruto e líquido do período. Vendas canceladas não entram.</span></div>
      </div>
      <div class="filtros">
        <mat-button-toggle-group [value]="periodo" (change)="escolher($event.value)" aria-label="Período">
          <mat-button-toggle value="mes">Este mês</mat-button-toggle><mat-button-toggle value="anterior">Mês anterior</mat-button-toggle>
          <mat-button-toggle value="ano">Este ano</mat-button-toggle><mat-button-toggle value="personalizado">Personalizado</mat-button-toggle>
        </mat-button-toggle-group>
        @if (periodo === 'personalizado') {
          <mat-form-field subscriptSizing="dynamic" class="periodo"><mat-label>Período</mat-label>
            <mat-date-range-input [rangePicker]="p"><input matStartDate [(ngModel)]="de" placeholder="Início" />
              <input matEndDate [(ngModel)]="ate" (dateChange)="carregar()" placeholder="Fim" /></mat-date-range-input>
            <mat-datepicker-toggle matIconSuffix [for]="p" /><mat-date-range-picker #p /></mat-form-field>
        }
      </div>
      @if (carregando()) { <mat-progress-bar mode="indeterminate" /> }
      @if (r(); as r) {
        <div class="destaques">
          <div class="superficie card"><span>Receita líquida</span><strong class="tabular">{{ r.receitaLiquida | currency }}</strong><small>{{ r.quantidadeVendas }} venda(s)</small></div>
          <div class="superficie card"><span>Lucro bruto</span><strong class="tabular">{{ r.lucroBruto | currency }}</strong><small>margem {{ r.margemBruta | number: '1.1-1' }}%</small></div>
          <div class="superficie card principal" [class.prejuizo]="r.lucroLiquido < 0"><span>Lucro líquido</span><strong class="tabular">{{ r.lucroLiquido | currency }}</strong><small>margem {{ r.margemLiquida | number: '1.1-1' }}%</small></div>
        </div>
        <div class="superficie dre">
          <h2>Demonstrativo · {{ r.de | date: 'dd/MM/yyyy' }} a {{ r.ate | date: 'dd/MM/yyyy' }}</h2>
          <div class="linha"><span>Receita bruta de vendas</span><span class="tabular">{{ r.receitaBruta | currency }}</span></div>
          <div class="linha menos"><span>(−) Descontos concedidos</span><span class="tabular">{{ r.descontos | currency }}</span></div>
          <div class="linha subtotal"><span>= Receita líquida</span><span class="tabular">{{ r.receitaLiquida | currency }}</span></div>
          <div class="linha menos"><span>(−) Custo das mercadorias vendidas (CMV)</span><span class="tabular">{{ r.cmv | currency }}</span></div>
          <div class="linha subtotal"><span>= Lucro bruto</span><span class="tabular">{{ r.lucroBruto | currency }}</span></div>
          <div class="linha menos"><span>(−) Taxas de cartão</span><span class="tabular">{{ r.taxasCartao | currency }}</span></div>
          <div class="linha menos"><span>(−) Despesas operacionais</span><span class="tabular">{{ r.despesasOperacionais | currency }}</span></div>
          @for (d of r.despesas; track d.descricao) { <div class="linha detalhe"><span>{{ d.descricao }}</span><span class="tabular">{{ d.valor | currency }}</span></div> }
          <div class="linha mais"><span>(+) Outras receitas</span><span class="tabular">{{ r.outrasReceitas | currency }}</span></div>
          @for (d of r.receitas; track d.descricao) { <div class="linha detalhe"><span>{{ d.descricao }}</span><span class="tabular">{{ d.valor | currency }}</span></div> }
          <div class="linha final" [class.prejuizo]="r.lucroLiquido < 0"><span>= Lucro líquido</span><span class="tabular">{{ r.lucroLiquido | currency }}</span></div>
          <p class="nota texto-secundario">
            Vendas pela data da venda; despesas e outras receitas pela data do pagamento. Compras de mercadoria não são despesa:
            viram estoque e entram no CMV quando vendidas. Movimento de caixa no período: entradas {{ r.entradasCaixa | currency }},
            saídas {{ r.saidasCaixa | currency }}.
          </p>
        </div>
      }
    </section>
  `,
  styles: `.destaques { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 14px; margin-bottom: 16px; }
    .card { display: flex; flex-direction: column; gap: 4px; padding: 18px 20px; span { font-size: 13px; color: var(--mat-sys-on-surface-variant); }
      strong { font-size: 26px; font-weight: 700; letter-spacing: -0.02em; } small { font-size: 12px; color: var(--mat-sys-on-surface-variant); }
      &.principal { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); border-color: transparent; span, small { color: inherit; opacity: .85; } }
      &.prejuizo { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); } }
    .dre { padding: 20px 24px; max-width: 760px; h2 { font-size: 15px; font-weight: 650; margin: 0 0 12px; } }
    .linha { display: flex; justify-content: space-between; padding: 8px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
    .menos span:last-child { color: var(--mat-sys-error); } .mais span:last-child { color: var(--mat-sys-primary); }
    .subtotal { font-weight: 650; } .detalhe { padding: 4px 0 4px 20px; font-size: 13px; color: var(--mat-sys-on-surface-variant); border-bottom-style: dashed; }
    .final { font-size: 18px; font-weight: 700; border-bottom: 0; border-top: 2px solid var(--mat-sys-on-surface); margin-top: 4px; padding-top: 12px; }
    .final.prejuizo span:last-child { color: var(--mat-sys-error); } .nota { font-size: 12px; margin: 16px 0 0; }`,
})
export class ResultadoPagina implements OnInit {
  private readonly servico = inject(FinanceiroService);
  private readonly snack = inject(MatSnackBar);
  protected readonly r = signal<Resultado | null>(null);
  protected readonly carregando = signal(true);
  protected periodo: Periodo = 'mes';
  protected de: Date | null = null;
  protected ate: Date | null = null;

  async ngOnInit(): Promise<void> { this.escolher('mes'); }

  protected escolher(p: Periodo): void {
    this.periodo = p;
    const hoje = new Date();
    if (p === 'mes') { this.de = new Date(hoje.getFullYear(), hoje.getMonth(), 1); this.ate = hoje; }
    if (p === 'anterior') { this.de = new Date(hoje.getFullYear(), hoje.getMonth() - 1, 1); this.ate = new Date(hoje.getFullYear(), hoje.getMonth(), 0); }
    if (p === 'ano') { this.de = new Date(hoje.getFullYear(), 0, 1); this.ate = hoje; }
    if (p !== 'personalizado') this.carregar();
  }

  protected async carregar(): Promise<void> {
    if (!this.de || !this.ate) return;
    this.carregando.set(true);
    try {
      this.r.set(await firstValueFrom(this.servico.resultado(dataIso(this.de)!, dataIso(this.ate)!)));
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
