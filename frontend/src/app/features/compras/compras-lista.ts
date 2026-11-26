import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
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
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { CompraResumo, ComprasService, StatusCompra } from './compras.service';
import { CompraDetalheDialogo } from './compra-detalhe-dialogo';

@Component({
  selector: 'app-compras-lista',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div><h1>Compras</h1><span class="subtitulo">Mercadorias recebidas de fornecedores.</span></div>
        <div class="botoes"><a mat-flat-button routerLink="/compras/nova"><mat-icon>add</mat-icon> Nova compra</a></div>
      </div>
      <div class="filtros">
        <mat-form-field subscriptSizing="dynamic"><mat-label>Nº da compra</mat-label>
          <input matInput type="number" [(ngModel)]="numero" (ngModelChange)="digitou()" /></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Nota fiscal</mat-label>
          <input matInput [(ngModel)]="notaFiscal" (ngModelChange)="digitou()" /></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Situação</mat-label>
          <mat-select [(ngModel)]="status" (selectionChange)="recarregar(true)">
            <mat-option [value]="null">Todas</mat-option><mat-option value="Recebida">Recebidas</mat-option><mat-option value="Cancelada">Canceladas</mat-option>
          </mat-select></mat-form-field>
        <mat-form-field subscriptSizing="dynamic" class="periodo"><mat-label>Período</mat-label>
          <mat-date-range-input [rangePicker]="periodo">
            <input matStartDate [(ngModel)]="de" (dateChange)="recarregar(true)" placeholder="Início" />
            <input matEndDate [(ngModel)]="ate" (dateChange)="recarregar(true)" placeholder="Fim" />
          </mat-date-range-input>
          <mat-datepicker-toggle matIconSuffix [for]="periodo" /><mat-date-range-picker #periodo /></mat-form-field>
      </div>
      <div class="tabela-container">
        @if (carregando()) { <mat-progress-bar mode="indeterminate" /> }
        <table mat-table [dataSource]="itens()">
          <ng-container matColumnDef="numero"><th mat-header-cell *matHeaderCellDef>Nº</th><td mat-cell *matCellDef="let c"><strong>{{ c.numero }}</strong></td></ng-container>
          <ng-container matColumnDef="data"><th mat-header-cell *matHeaderCellDef>Data</th><td mat-cell *matCellDef="let c">{{ c.data | date: 'dd/MM/yyyy' }}</td></ng-container>
          <ng-container matColumnDef="fornecedor"><th mat-header-cell *matHeaderCellDef>Fornecedor</th><td mat-cell *matCellDef="let c">{{ c.fornecedorNome }}</td></ng-container>
          <ng-container matColumnDef="nf"><th mat-header-cell *matHeaderCellDef>NF</th><td mat-cell *matCellDef="let c">{{ c.numeroNotaFiscal ?? '—' }}</td></ng-container>
          <ng-container matColumnDef="itens"><th mat-header-cell *matHeaderCellDef class="numero">Itens</th><td mat-cell *matCellDef="let c" class="numero">{{ c.quantidadeItens }}</td></ng-container>
          <ng-container matColumnDef="condicao"><th mat-header-cell *matHeaderCellDef>Pagamento</th><td mat-cell *matCellDef="let c">{{ c.condicao === 'AVista' ? 'À vista' : 'A prazo' }}</td></ng-container>
          <ng-container matColumnDef="total"><th mat-header-cell *matHeaderCellDef class="numero">Total</th>
            <td mat-cell *matCellDef="let c" class="numero" [class.riscado]="c.status === 'Cancelada'">{{ c.total | currency }}</td></ng-container>
          <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>Situação</th>
            <td mat-cell *matCellDef="let c"><span class="selo" [class.sucesso]="c.status === 'Recebida'" [class.perigo]="c.status === 'Cancelada'">{{ c.status }}</span></td></ng-container>
          <tr mat-header-row *matHeaderRowDef="colunas"></tr>
          <tr mat-row *matRowDef="let c; columns: colunas" class="clicavel" tabindex="0" (click)="abrir(c)" (keydown.enter)="abrir(c)"
              [attr.aria-label]="'Abrir compra número ' + c.numero"></tr>
          <tr class="mat-row" *matNoDataRow><td class="mat-cell estado-vazio" [attr.colspan]="colunas.length">
            @if (carregando()) { Carregando… } @else { <mat-icon aria-hidden="true">inventory</mat-icon><p>Nenhuma compra encontrada.</p>
              <a mat-stroked-button routerLink="/compras/nova">Registrar compra</a> }</td></tr>
        </table>
        <mat-paginator [length]="total()" [pageIndex]="pagina - 1" [pageSize]="tamanho" [pageSizeOptions]="[25, 50, 100]"
                       (page)="paginar($event)" showFirstLastButtons />
      </div>
    </section>
  `,
  styles: `table { min-width: 860px; } .clicavel { cursor: pointer; } .riscado { text-decoration: line-through; color: var(--mat-sys-on-surface-variant); }`,
})
export class ComprasLista implements OnInit {
  private readonly servico = inject(ComprasService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly colunas = ['numero', 'data', 'fornecedor', 'nf', 'itens', 'condicao', 'total', 'status'];
  protected readonly itens = signal<CompraResumo[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);
  protected numero: number | null = null;
  protected notaFiscal = '';
  protected status: StatusCompra | null = null;
  protected de: Date | null = null;
  protected ate: Date | null = null;
  protected pagina = 1;
  protected tamanho = 25;
  private readonly digitou$ = new Subject<void>();

  constructor() { this.digitou$.pipe(debounceTime(400), takeUntilDestroyed()).subscribe(() => this.recarregar(true)); }
  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected digitou(): void { this.digitou$.next(); }
  protected paginar(e: PageEvent): void { this.pagina = e.pageIndex + 1; this.tamanho = e.pageSize; this.recarregar(); }

  protected abrir(c: CompraResumo): void {
    this.dialogo.open(CompraDetalheDialogo, { data: c.id, width: '720px', maxWidth: '95vw', autoFocus: 'dialog' })
      .afterClosed().subscribe(alterou => { if (alterou) this.recarregar(); });
  }

  protected async recarregar(primeira = false): Promise<void> {
    if (primeira) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.listar({
        numero: this.numero || null, notaFiscal: this.notaFiscal.trim(), status: this.status,
        de: dataIso(this.de), ate: dataIso(this.ate), pagina: this.pagina, tamanho: this.tamanho,
      }));
      this.itens.set(r.itens);
      this.total.set(r.total);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
