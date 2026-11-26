import { Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { Produto, ProdutosService, TipoMovimentacao } from './produtos.service';

@Component({
  selector: 'app-ajuste-estoque-dialogo',
  imports: [DecimalPipe, ReactiveFormsModule, MatButtonModule, MatButtonToggleModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Ajustar estoque</h2>
    <mat-dialog-content>
      <p class="produto"><code>{{ produto.sku }}</code> {{ produto.nome }}</p>
      <form [formGroup]="form" id="form-ajuste" (ngSubmit)="salvar()">
        <mat-button-toggle-group formControlName="tipo" aria-label="Tipo de ajuste" class="tipo">
          <mat-button-toggle value="Entrada">Entrada (+)</mat-button-toggle>
          <mat-button-toggle value="Saida">Saída (−)</mat-button-toggle>
        </mat-button-toggle-group>
        <mat-form-field class="campo-largo">
          <mat-label>Quantidade (un)</mat-label>
          <input matInput type="number" inputmode="numeric" min="1" step="1" formControlName="quantidade" required />
          <mat-error>Informe um número inteiro maior que zero.</mat-error>
        </mat-form-field>
        <mat-form-field class="campo-largo">
          <mat-label>Justificativa</mat-label>
          <textarea matInput formControlName="justificativa" rows="3" maxlength="500" required
                    placeholder="Ex.: inventário, avaria, devolução ao fornecedor"></textarea>
          <mat-error>Descreva o motivo (mínimo 5 caracteres).</mat-error>
        </mat-form-field>
      </form>
      <p class="resumo">
        Saldo atual: <strong>{{ produto.quantidadeEstoque | number }}</strong> →
        após o ajuste: <strong [class.negativo]="saldoFinal() < 0">{{ saldoFinal() | number }}</strong>
      </p>
      @if (saldoFinal() < 0 && !podeNegativo) {
        <p class="erro-formulario">O estoque não pode ficar negativo sem permissão específica.</p>
      }
      @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-ajuste" [disabled]="salvando() || (saldoFinal() < 0 && !podeNegativo)">Confirmar ajuste</button>
    </mat-dialog-actions>
  `,
  styles: `
    .produto { margin: 0 0 12px; } .tipo { margin-bottom: 16px; }
    .resumo { margin: 0; } .negativo { color: var(--mat-sys-error); }
  `,
})
export class AjusteEstoqueDialogo {
  private readonly ref = inject(MatDialogRef<AjusteEstoqueDialogo, boolean>);
  private readonly servico = inject(ProdutosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly produto = inject<Produto>(MAT_DIALOG_DATA);
  protected readonly podeNegativo = inject(SessaoService).pode(Permissao.EstoquePermitirNegativo);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    tipo: ['Entrada' as TipoMovimentacao, Validators.required],
    quantidade: [1, [Validators.required, Validators.min(1), Validators.pattern(/^\d+$/)]],
    justificativa: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(500)]],
  });

  private readonly valores = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });
  protected readonly saldoFinal = computed(() => {
    const qtd = Number(this.valores().quantidade) || 0;
    return this.produto.quantidadeEstoque + (this.valores().tipo === 'Saida' ? -qtd : qtd);
  });

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    this.salvando.set(true);
    this.erro.set(null);
    try {
      const m = await firstValueFrom(this.servico.ajustar(this.produto.id, v.tipo, Number(v.quantidade), v.justificativa.trim()));
      this.snack.open(`Estoque ajustado. Novo saldo: ${m.saldoPosterior} un.`, 'OK', { duration: 4000 });
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
