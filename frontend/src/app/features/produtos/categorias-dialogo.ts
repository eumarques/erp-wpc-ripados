import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatListModule } from '@angular/material/list';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { Categoria, ProdutosService } from './produtos.service';

@Component({
  selector: 'app-categorias-dialogo',
  imports: [
    ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatListModule, MatSlideToggleModule, MatTooltipModule,
  ],
  template: `
    <h2 mat-dialog-title>Categorias</h2>
    <mat-dialog-content>
      <form class="nova" (ngSubmit)="criar()">
        <mat-form-field subscriptSizing="dynamic">
          <mat-label>Nova categoria</mat-label>
          <input matInput [formControl]="nova" placeholder="Ex.: Placas, Presilhas, Acabamentos" />
        </mat-form-field>
        <button mat-flat-button type="submit" [disabled]="nova.invalid || salvando()">Adicionar</button>
      </form>
      @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
      <mat-list>
        @for (c of categorias(); track c.id) {
          <mat-list-item>
            @if (editando() === c.id) {
              <div class="linha">
                <input class="edicao" [formControl]="nomeEdicao" aria-label="Nome da categoria" (keydown.enter)="renomear(c)" (keydown.escape)="editando.set(null)" />
                <button mat-icon-button type="button" (click)="renomear(c)" aria-label="Salvar"><mat-icon>check</mat-icon></button>
                <button mat-icon-button type="button" (click)="editando.set(null)" aria-label="Cancelar"><mat-icon>close</mat-icon></button>
              </div>
            } @else {
              <div class="linha">
                <span class="nome" [class.inativa]="!c.ativo">{{ c.nome }}
                  <small class="texto-secundario">· {{ c.quantidadeProdutos }} produto(s)</small></span>
                <button mat-icon-button type="button" (click)="iniciarEdicao(c)" aria-label="Renomear"><mat-icon>edit</mat-icon></button>
                <mat-slide-toggle [checked]="c.ativo" (change)="alternar(c, $event.checked)"
                                  [matTooltip]="c.ativo ? 'Ativa' : 'Inativa'" aria-label="Categoria ativa" />
              </div>
            }
          </mat-list-item>
        } @empty {
          <p class="texto-secundario">Nenhuma categoria cadastrada.</p>
        }
      </mat-list>
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-button type="button" mat-dialog-close>Fechar</button></mat-dialog-actions>
  `,
  styles: `
    .nova { display: flex; gap: 12px; align-items: center; padding-top: 8px; mat-form-field { flex: 1; } }
    .linha { display: flex; align-items: center; gap: 4px; width: 100%; }
    .nome { flex: 1; } .inativa { text-decoration: line-through; color: var(--mat-sys-on-surface-variant); }
    .edicao { flex: 1; font: inherit; padding: 6px 8px; border: 1px solid var(--mat-sys-outline); border-radius: 6px; }
  `,
})
export class CategoriasDialogo implements OnInit {
  private readonly servico = inject(ProdutosService);
  protected readonly categorias = signal<Categoria[]>([]);
  protected readonly editando = signal<string | null>(null);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly nova = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] });
  protected readonly nomeEdicao = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] });

  async ngOnInit(): Promise<void> { await this.carregar(); }

  protected async criar(): Promise<void> {
    if (this.nova.invalid) return;
    await this.executar(async () => {
      await firstValueFrom(this.servico.criarCategoria(this.nova.value.trim()));
      this.nova.reset();
    });
  }

  protected iniciarEdicao(c: Categoria): void {
    this.nomeEdicao.setValue(c.nome);
    this.editando.set(c.id);
  }

  protected async renomear(c: Categoria): Promise<void> {
    if (this.nomeEdicao.invalid) return;
    await this.executar(async () => {
      await firstValueFrom(this.servico.atualizarCategoria(c.id, this.nomeEdicao.value.trim(), c.ativo));
      this.editando.set(null);
    });
  }

  protected async alternar(c: Categoria, ativo: boolean): Promise<void> {
    await this.executar(() => firstValueFrom(this.servico.atualizarCategoria(c.id, c.nome, ativo)).then(() => undefined));
  }

  private async executar(acao: () => Promise<void>): Promise<void> {
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await acao();
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
      await this.carregar();
    }
  }

  private async carregar(): Promise<void> {
    this.categorias.set(await firstValueFrom(this.servico.categorias()));
  }
}
