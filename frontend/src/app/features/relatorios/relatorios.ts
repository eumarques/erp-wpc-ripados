import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { ComissaoVendedor, RelatoriosService } from './relatorios.service';

type Arquivo = 'vendas' | 'produtos-vendidos' | 'estoque' | 'comissoes';

@Component({
  selector: 'app-relatorios',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [CurrencyPipe, FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatProgressSpinnerModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div><h1>Relatórios</h1><span class="subtitulo">Exportação em planilha (CSV) compatível com Excel e Google Planilhas.</span></div>
      </div>
      <div class="filtros">
        <mat-form-field subscriptSizing="dynamic" class="periodo"><mat-label>Período (vendas)</mat-label>
          <mat-date-range-input [rangePicker]="p"><input matStartDate [(ngModel)]="de" (dateChange)="carregarComissoes()" placeholder="Início" /><input matEndDate [(ngModel)]="ate" (dateChange)="carregarComissoes()" placeholder="Fim" /></mat-date-range-input>
          <mat-datepicker-toggle matIconSuffix [for]="p" /><mat-date-range-picker #p /></mat-form-field>
      </div>
      <div class="cards">
        @for (r of relatorios; track r.arquivo) {
          <article class="superficie card">
            <span class="icone"><mat-icon aria-hidden="true">{{ r.icone }}</mat-icon></span>
            <h2>{{ r.titulo }}</h2>
            <p class="texto-secundario">{{ r.descricao }}</p>
            <button mat-stroked-button type="button" (click)="baixar(r.arquivo)" [disabled]="baixando() === r.arquivo">
              <span class="botao-carregando">
                @if (baixando() === r.arquivo) { <mat-progress-spinner diameter="16" mode="indeterminate" aria-hidden="true" /> }
                @else { <mat-icon aria-hidden="true">download</mat-icon> } Baixar CSV
              </span>
            </button>
          </article>
        }
      </div>

      <section class="superficie comissoes" aria-labelledby="titulo-comissoes">
        <div class="cabecalho-comissoes">
          <h2 id="titulo-comissoes">Comissões por vendedor</h2>
          <span class="texto-secundario">Vendas concluídas no período · % vigente na data de cada venda</span>
        </div>
        @if (comissoes(); as lista) {
          @if (lista.length) {
            <table class="tabela-simples">
              <thead><tr><th>Vendedor</th><th class="numero">Vendas</th><th class="numero">Total vendido</th><th class="numero">Comissão</th></tr></thead>
              <tbody>
                @for (c of lista; track c.vendedorId) {
                  <tr><td>{{ c.vendedor }}</td><td class="numero">{{ c.vendas }}</td>
                    <td class="numero">{{ c.totalVendido | currency }}</td><td class="numero"><strong>{{ c.comissao | currency }}</strong></td></tr>
                }
              </tbody>
              <tfoot><tr><th>Total</th><th class="numero">{{ totalComissoes().vendas }}</th>
                <th class="numero">{{ totalComissoes().totalVendido | currency }}</th><th class="numero">{{ totalComissoes().comissao | currency }}</th></tr></tfoot>
            </table>
          } @else {
            <p class="texto-secundario">Nenhuma venda concluída no período.</p>
          }
        } @else {
          <p class="texto-secundario">Carregando…</p>
        }
      </section>
    </section>
  `,
  styles: `.cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 16px; }
    .card { display: flex; flex-direction: column; align-items: flex-start; gap: 6px; padding: 20px;
      h2 { font-size: 16px; font-weight: 650; margin: 8px 0 0; } p { margin: 0 0 12px; flex: 1; font-size: 13px; } }
    .icone { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 10px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .comissoes { margin-top: 24px; padding: 20px; overflow-x: auto; }
    .cabecalho-comissoes { display: flex; flex-wrap: wrap; align-items: baseline; gap: 4px 12px; margin-bottom: 12px;
      h2 { font-size: 16px; font-weight: 650; margin: 0; } span { font-size: 13px; } }
    .tabela-simples { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums;
      th, td { padding: 8px 12px; text-align: left; border-bottom: 1px solid var(--mat-sys-outline-variant); }
      .numero { text-align: right; } tfoot th { border-bottom: 0; } }`,
})
export class Relatorios implements OnInit {
  private readonly servico = inject(RelatoriosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly baixando = signal<Arquivo | null>(null);
  protected de: Date | null = new Date(new Date().getFullYear(), new Date().getMonth(), 1);
  protected ate: Date | null = new Date();
  protected readonly comissoes = signal<ComissaoVendedor[] | null>(null);
  protected readonly totalComissoes = computed(() => (this.comissoes() ?? []).reduce(
    (t, c) => ({ vendas: t.vendas + c.vendas, totalVendido: t.totalVendido + c.totalVendido, comissao: t.comissao + c.comissao }),
    { vendas: 0, totalVendido: 0, comissao: 0 }));

  ngOnInit(): void { this.carregarComissoes(); }

  protected async carregarComissoes(): Promise<void> {
    if (!this.de || !this.ate) return;
    try {
      this.comissoes.set(await firstValueFrom(this.servico.comissoes(dataIso(this.de)!, dataIso(this.ate)!)));
    } catch (e) {
      this.comissoes.set([]);
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
  }

  protected readonly relatorios: { arquivo: Arquivo; titulo: string; descricao: string; icone: string }[] = [
    { arquivo: 'vendas', titulo: 'Vendas do período', icone: 'receipt_long',
      descricao: 'Uma linha por venda: cliente, vendedor, situação, descontos, taxas, custo, lucro bruto e formas de pagamento.' },
    { arquivo: 'produtos-vendidos', titulo: 'Produtos vendidos', icone: 'leaderboard',
      descricao: 'Quantidade, faturamento, custo, lucro e margem por produto (somente vendas concluídas).' },
    { arquivo: 'estoque', titulo: 'Posição de estoque', icone: 'inventory_2',
      descricao: 'Saldo atual, mínimo, custo médio e valor em estoque de cada produto ativo (não depende do período).' },
    { arquivo: 'comissoes', titulo: 'Comissões', icone: 'payments',
      descricao: 'Vendas, total vendido e comissão de cada vendedor no período (somente vendas concluídas).' },
  ];

  protected async baixar(arquivo: Arquivo): Promise<void> {
    if (arquivo !== 'estoque' && (!this.de || !this.ate)) {
      this.snack.open('Selecione o período.', 'OK', { duration: 3000 });
      return;
    }
    this.baixando.set(arquivo);
    try {
      const de = dataIso(this.de)!, ate = dataIso(this.ate)!;
      const blob = await firstValueFrom(arquivo === 'estoque' ? this.servico.baixar(arquivo) : this.servico.baixar(arquivo, de, ate));
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = arquivo === 'estoque' ? `estoque_${dataIso(new Date())}.csv` : `${arquivo}_${de}_a_${ate}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.baixando.set(null);
    }
  }
}
