import { Component, inject, signal } from '@angular/core';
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
import { RelatoriosService } from './relatorios.service';

type Arquivo = 'vendas' | 'produtos-vendidos' | 'estoque';

@Component({
  selector: 'app-relatorios',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatProgressSpinnerModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div><h1>Relatórios</h1><span class="subtitulo">Exportação em planilha (CSV) compatível com Excel e Google Planilhas.</span></div>
      </div>
      <div class="filtros">
        <mat-form-field subscriptSizing="dynamic" class="periodo"><mat-label>Período (vendas)</mat-label>
          <mat-date-range-input [rangePicker]="p"><input matStartDate [(ngModel)]="de" placeholder="Início" /><input matEndDate [(ngModel)]="ate" placeholder="Fim" /></mat-date-range-input>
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
    </section>
  `,
  styles: `.cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 16px; }
    .card { display: flex; flex-direction: column; align-items: flex-start; gap: 6px; padding: 20px;
      h2 { font-size: 16px; font-weight: 650; margin: 8px 0 0; } p { margin: 0 0 12px; flex: 1; font-size: 13px; } }
    .icone { display: grid; place-items: center; width: 40px; height: 40px; border-radius: 10px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }`,
})
export class Relatorios {
  private readonly servico = inject(RelatoriosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly baixando = signal<Arquivo | null>(null);
  protected de: Date | null = new Date(new Date().getFullYear(), new Date().getMonth(), 1);
  protected ate: Date | null = new Date();

  protected readonly relatorios: { arquivo: Arquivo; titulo: string; descricao: string; icone: string }[] = [
    { arquivo: 'vendas', titulo: 'Vendas do período', icone: 'receipt_long',
      descricao: 'Uma linha por venda: cliente, vendedor, situação, descontos, taxas, custo, lucro bruto e formas de pagamento.' },
    { arquivo: 'produtos-vendidos', titulo: 'Produtos vendidos', icone: 'leaderboard',
      descricao: 'Quantidade, faturamento, custo, lucro e margem por produto (somente vendas concluídas).' },
    { arquivo: 'estoque', titulo: 'Posição de estoque', icone: 'inventory_2',
      descricao: 'Saldo atual, mínimo, custo médio e valor em estoque de cada produto ativo (não depende do período).' },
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
