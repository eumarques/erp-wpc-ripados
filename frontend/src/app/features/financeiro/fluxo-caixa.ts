import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { ROTULO_FORMA } from '../vendas/vendas.service';
import { Categoria, FinanceiroService, Lancamento, ROTULO_ORIGEM_LANCAMENTO, TipoLancamento } from './financeiro.service';
import { NovaContaDialogo } from './conta-dialogos';

@Component({
  selector: 'app-fluxo-caixa',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [CurrencyPipe, DatePipe, FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div><h1>Fluxo de caixa</h1><span class="subtitulo">Todas as entradas e saídas realizadas (vendas, pagamentos, recebimentos e lançamentos).</span></div>
        @if (podeGerenciar) { <div class="botoes"><button mat-flat-button type="button" (click)="novo()"><mat-icon>add</mat-icon> Lançamento avulso</button></div> }
      </div>
      <div class="totais">
        <div class="superficie total"><span>Entradas</span><strong class="tabular positivo">{{ entradas() | currency }}</strong></div>
        <div class="superficie total"><span>Saídas</span><strong class="tabular negativo">{{ saidas() | currency }}</strong></div>
        <div class="superficie total"><span>Saldo do período</span><strong class="tabular" [class.negativo]="entradas() - saidas() < 0">{{ entradas() - saidas() | currency }}</strong></div>
      </div>
      <div class="filtros">
        <mat-form-field subscriptSizing="dynamic" class="periodo"><mat-label>Período</mat-label>
          <mat-date-range-input [rangePicker]="periodo">
            <input matStartDate [(ngModel)]="de" (dateChange)="recarregar(true)" placeholder="Início" />
            <input matEndDate [(ngModel)]="ate" (dateChange)="recarregar(true)" placeholder="Fim" />
          </mat-date-range-input><mat-datepicker-toggle matIconSuffix [for]="periodo" /><mat-date-range-picker #periodo /></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Tipo</mat-label>
          <mat-select [(ngModel)]="tipo" (selectionChange)="recarregar(true)"><mat-option [value]="null">Todos</mat-option>
            <mat-option value="Entrada">Entradas</mat-option><mat-option value="Saida">Saídas</mat-option></mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Categoria</mat-label>
          <mat-select [(ngModel)]="categoriaId" (selectionChange)="recarregar(true)"><mat-option [value]="null">Todas</mat-option>
            @for (c of categorias(); track c.id) { <mat-option [value]="c.id">{{ c.nome }}</mat-option> }</mat-select></mat-form-field>
      </div>
      <div class="tabela-container">
        @if (carregando()) { <mat-progress-bar mode="indeterminate" /> }
        <table mat-table [dataSource]="itens()">
          <ng-container matColumnDef="data"><th mat-header-cell *matHeaderCellDef>Data</th><td mat-cell *matCellDef="let l" class="nowrap">{{ l.data | date: 'dd/MM/yyyy HH:mm' }}</td></ng-container>
          <ng-container matColumnDef="descricao"><th mat-header-cell *matHeaderCellDef>Descrição</th>
            <td mat-cell *matCellDef="let l">{{ l.descricao }}<div class="texto-secundario pequeno">{{ origem(l) }}</div></td></ng-container>
          <ng-container matColumnDef="categoria"><th mat-header-cell *matHeaderCellDef>Categoria</th><td mat-cell *matCellDef="let l">{{ l.categoriaNome }}</td></ng-container>
          <ng-container matColumnDef="forma"><th mat-header-cell *matHeaderCellDef>Forma</th><td mat-cell *matCellDef="let l">{{ forma(l) }}</td></ng-container>
          <ng-container matColumnDef="usuario"><th mat-header-cell *matHeaderCellDef>Usuário</th><td mat-cell *matCellDef="let l" class="nowrap">{{ l.usuarioNome }}</td></ng-container>
          <ng-container matColumnDef="valor"><th mat-header-cell *matHeaderCellDef class="numero">Valor</th>
            <td mat-cell *matCellDef="let l" class="numero" [class.positivo]="l.tipo === 'Entrada'" [class.negativo]="l.tipo === 'Saida'">
              {{ l.tipo === 'Entrada' ? '+' : '−' }} {{ l.valor | currency }}</td></ng-container>
          <tr mat-header-row *matHeaderRowDef="colunas"></tr>
          <tr mat-row *matRowDef="let l; columns: colunas"></tr>
          <tr class="mat-row" *matNoDataRow><td class="mat-cell estado-vazio" [attr.colspan]="colunas.length">{{ carregando() ? 'Carregando…' : 'Nenhum lançamento no período.' }}</td></tr>
        </table>
        <mat-paginator [length]="total()" [pageIndex]="pagina - 1" [pageSize]="tamanho" [pageSizeOptions]="[50, 100]" (page)="paginar($event)" showFirstLastButtons />
      </div>
    </section>
  `,
  styles: `.totais { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; margin-bottom: 12px; }
    .total { display: flex; flex-direction: column; gap: 4px; padding: 14px 16px; span { font-size: 13px; color: var(--mat-sys-on-surface-variant); } strong { font-size: 20px; font-weight: 700; } }
    .positivo { color: var(--mat-sys-primary); } .negativo { color: var(--mat-sys-error); }
    table { min-width: 900px; } .nowrap { white-space: nowrap; } .pequeno { font-size: 12px; }`,
})
export class FluxoCaixa implements OnInit {
  private readonly servico = inject(FinanceiroService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly podeGerenciar = inject(SessaoService).pode(Permissao.FinanceiroGerenciar);
  protected readonly colunas = ['data', 'descricao', 'categoria', 'forma', 'usuario', 'valor'];
  protected readonly itens = signal<Lancamento[]>([]);
  protected readonly categorias = signal<Categoria[]>([]);
  protected readonly total = signal(0);
  protected readonly entradas = signal(0);
  protected readonly saidas = signal(0);
  protected readonly carregando = signal(true);
  protected de: Date | null = new Date(new Date().getFullYear(), new Date().getMonth(), 1);
  protected ate: Date | null = new Date();
  protected tipo: TipoLancamento | null = null;
  protected categoriaId: string | null = null;
  protected pagina = 1;
  protected tamanho = 50;

  async ngOnInit(): Promise<void> {
    try { this.categorias.set(await firstValueFrom(this.servico.categorias())); } catch { /* filtro opcional */ }
    await this.recarregar();
  }

  protected origem(l: Lancamento): string { return ROTULO_ORIGEM_LANCAMENTO[l.origem] ?? l.origem; }
  protected forma(l: Lancamento): string { return l.formaPagamento ? ROTULO_FORMA[l.formaPagamento] : '—'; }
  protected paginar(e: PageEvent): void { this.pagina = e.pageIndex + 1; this.tamanho = e.pageSize; this.recarregar(); }

  protected novo(): void {
    this.dialogo.open(NovaContaDialogo, { data: { modo: 'lancamento' }, width: '620px', maxWidth: '95vw' })
      .afterClosed().subscribe(ok => { if (ok) { this.snack.open('Lançamento registrado.', 'OK', { duration: 3000 }); this.recarregar(); } });
  }

  protected async recarregar(primeira = false): Promise<void> {
    if (primeira) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.lancamentos({ de: dataIso(this.de), ate: dataIso(this.ate), tipo: this.tipo,
        categoriaId: this.categoriaId, pagina: this.pagina, tamanho: this.tamanho }));
      this.itens.set(r.pagina.itens);
      this.total.set(r.pagina.total);
      this.entradas.set(r.entradas);
      this.saidas.set(r.saidas);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
