import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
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
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { TelefonePipe } from '../../core/formatacao';
import { mensagemErro } from '../../core/http/erros';
import { CadastrosService, FornecedorResumo } from './cadastros.service';
import { FornecedorDialogo } from './fornecedor-dialogo';

@Component({
  selector: 'app-fornecedores-lista',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatPaginatorModule,
    MatProgressBarModule, MatSelectModule, MatTableModule, TelefonePipe],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <h1>Fornecedores</h1>
        @if (podeGerenciar) {
          <div class="botoes"><button mat-flat-button type="button" (click)="abrir(null)"><mat-icon>add_business</mat-icon> Novo fornecedor</button></div>
        }
      </div>
      <div class="filtros">
        <mat-form-field class="busca" subscriptSizing="dynamic"><mat-label>Buscar</mat-label><mat-icon matPrefix>search</mat-icon>
          <input matInput [(ngModel)]="busca" (ngModelChange)="buscar()" placeholder="Razão social, nome fantasia ou CNPJ" /></mat-form-field>
        <mat-form-field subscriptSizing="dynamic"><mat-label>Situação</mat-label>
          <mat-select [(ngModel)]="ativo" (selectionChange)="recarregar(true)">
            <mat-option [value]="true">Ativos</mat-option><mat-option [value]="false">Inativos</mat-option><mat-option [value]="null">Todos</mat-option>
          </mat-select></mat-form-field>
      </div>
      <div class="tabela-container">
        @if (carregando()) { <mat-progress-bar mode="indeterminate" /> }
        <table mat-table [dataSource]="itens()">
          <ng-container matColumnDef="nome"><th mat-header-cell *matHeaderCellDef>Fornecedor</th>
            <td mat-cell *matCellDef="let f"><strong class="nome">{{ f.nomeFantasia ?? f.razaoSocial }}</strong>
              @if (f.nomeFantasia) { <div class="texto-secundario pequeno">{{ f.razaoSocial }}</div> }</td></ng-container>
          <ng-container matColumnDef="documento"><th mat-header-cell *matHeaderCellDef>CNPJ / CPF</th>
            <td mat-cell *matCellDef="let f" class="tabular">{{ f.documento ?? '—' }}</td></ng-container>
          <ng-container matColumnDef="contato"><th mat-header-cell *matHeaderCellDef>Contato</th>
            <td mat-cell *matCellDef="let f">{{ f.telefone ? (f.telefone | telefone) : '' }}
              @if (f.email) { <div class="texto-secundario pequeno">{{ f.email }}</div> }
              @if (!f.telefone && !f.email) { — }</td></ng-container>
          <ng-container matColumnDef="cidade"><th mat-header-cell *matHeaderCellDef>Cidade</th>
            <td mat-cell *matCellDef="let f">{{ f.cidade ? f.cidade + (f.uf ? '/' + f.uf : '') : '—' }}</td></ng-container>
          <ng-container matColumnDef="situacao"><th mat-header-cell *matHeaderCellDef>Situação</th>
            <td mat-cell *matCellDef="let f"><span class="selo" [class.sucesso]="f.ativo">{{ f.ativo ? 'Ativo' : 'Inativo' }}</span></td></ng-container>
          <ng-container matColumnDef="acoes"><th mat-header-cell *matHeaderCellDef><span class="cdk-visually-hidden">Ações</span></th>
            <td mat-cell *matCellDef="let f" class="acoes">
              @if (podeGerenciar) { <button mat-icon-button type="button" (click)="abrir(f.id)" aria-label="Editar fornecedor"><mat-icon>edit</mat-icon></button> }
            </td></ng-container>
          <tr mat-header-row *matHeaderRowDef="colunas"></tr>
          <tr mat-row *matRowDef="let f; columns: colunas"></tr>
          <tr class="mat-row" *matNoDataRow><td class="mat-cell estado-vazio" [attr.colspan]="colunas.length">
            @if (carregando()) { Carregando… } @else { <mat-icon aria-hidden="true">local_shipping</mat-icon><p>Nenhum fornecedor encontrado.</p>
              @if (podeGerenciar) { <button mat-stroked-button type="button" (click)="abrir(null)">Cadastrar fornecedor</button> } }
          </td></tr>
        </table>
        <mat-paginator [length]="total()" [pageIndex]="pagina - 1" [pageSize]="tamanho" [pageSizeOptions]="[25, 50, 100]"
                       (page)="paginar($event)" showFirstLastButtons />
      </div>
    </section>
  `,
  styles: `table { min-width: 760px; } .acoes { text-align: right; width: 56px; } .nome { font-weight: 500; } .pequeno { font-size: 12px; }`,
})
export class FornecedoresLista implements OnInit {
  private readonly servico = inject(CadastrosService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly podeGerenciar = inject(SessaoService).pode(Permissao.FornecedoresGerenciar);
  protected readonly colunas = ['nome', 'documento', 'contato', 'cidade', 'situacao', 'acoes'];
  protected readonly itens = signal<FornecedorResumo[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);
  protected busca = '';
  protected ativo: boolean | null = true;
  protected pagina = 1;
  protected tamanho = 25;
  private readonly busca$ = new Subject<void>();

  constructor() { this.busca$.pipe(debounceTime(200), takeUntilDestroyed()).subscribe(() => this.recarregar(true)); }

  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected buscar(): void { this.busca$.next(); }
  protected paginar(e: PageEvent): void { this.pagina = e.pageIndex + 1; this.tamanho = e.pageSize; this.recarregar(); }

  protected abrir(id: string | null): void {
    this.dialogo.open(FornecedorDialogo, { data: id, width: '760px', maxWidth: '95vw' })
      .afterClosed().subscribe(f => { if (f) this.recarregar(); });
  }

  protected async recarregar(primeira = false): Promise<void> {
    if (primeira) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.fornecedores({ busca: this.busca, ativo: this.ativo, pagina: this.pagina, tamanho: this.tamanho }));
      this.itens.set(r.itens);
      this.total.set(r.total);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
