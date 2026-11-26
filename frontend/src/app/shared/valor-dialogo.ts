import { Component, inject } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface ValorDialogoDados {
  titulo: string; rotuloValor: string; valorInicial?: number | null; minimo?: number; ajuda?: string;
  rotuloTexto?: string; textoObrigatorio?: boolean; confirmar?: string; referencia?: { rotulo: string; valor: number };
}
export interface ValorDialogoResultado { valor: number; texto: string | null; }

/** Diálogo genérico "valor em R$ + texto" (abertura/fechamento de caixa, suprimento, sangria). */
@Component({
  selector: 'app-valor-dialogo',
  imports: [CurrencyPipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ d.titulo }}</h2>
    <mat-dialog-content>
      <form id="form-valor" (ngSubmit)="confirmar()" class="form">
        @if (d.referencia; as r) {
          <p class="referencia">{{ r.rotulo }}: <strong class="tabular">{{ r.valor | currency }}</strong></p>
        }
        <mat-form-field class="campo-largo">
          <mat-label>{{ d.rotuloValor }}</mat-label>
          <span matTextPrefix>R$&nbsp;</span>
          <input matInput type="number" inputmode="decimal" step="0.01" [min]="d.minimo ?? 0" [formControl]="valor" required cdkFocusInitial />
          @if (d.ajuda) { <mat-hint>{{ d.ajuda }}</mat-hint> }
          <mat-error>Informe um valor válido.</mat-error>
        </mat-form-field>
        @if (d.referencia; as r) {
          @if (diferenca() !== 0) {
            <p class="diferenca" [class.falta]="diferenca() < 0">
              {{ diferenca() < 0 ? 'Falta' : 'Sobra' }} de <strong>{{ (diferenca() < 0 ? -diferenca() : diferenca()) | currency }}</strong> em relação ao esperado.
            </p>
          }
        }
        @if (d.rotuloTexto) {
          <mat-form-field class="campo-largo">
            <mat-label>{{ d.rotuloTexto }}</mat-label>
            <input matInput [formControl]="texto" maxlength="200" [required]="!!d.textoObrigatorio || exigeTexto()" />
            <mat-error>Campo obrigatório.</mat-error>
          </mat-form-field>
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-valor">{{ d.confirmar ?? 'Confirmar' }}</button>
    </mat-dialog-actions>
  `,
  styles: `.form { padding-top: 8px; display: flex; flex-direction: column; gap: 4px; min-width: min(380px, 80vw); }
    .referencia { margin: 0 0 8px; } .diferenca { margin: 0 0 8px; color: var(--mat-sys-tertiary); } .diferenca.falta { color: var(--mat-sys-error); }`,
})
export class ValorDialogo {
  protected readonly d = inject<ValorDialogoDados>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ValorDialogo, ValorDialogoResultado>);
  protected readonly valor = new FormControl<number | null>(this.d.valorInicial ?? null,
    [Validators.required, Validators.min(this.d.minimo ?? 0)]);
  protected readonly texto = new FormControl('', { nonNullable: true });

  protected diferenca(): number {
    return this.d.referencia ? Math.round(((Number(this.valor.value) || 0) - this.d.referencia.valor) * 100) / 100 : 0;
  }

  /** No fechamento, havendo diferença, a observação passa a ser obrigatória (mesma regra do backend). */
  protected exigeTexto(): boolean { return !!this.d.referencia && this.diferenca() !== 0; }

  protected confirmar(): void {
    this.valor.markAsTouched();
    this.texto.markAsTouched();
    const precisaTexto = !!this.d.rotuloTexto && (this.d.textoObrigatorio || this.exigeTexto());
    if (this.valor.invalid || (precisaTexto && !this.texto.value.trim())) {
      if (precisaTexto) this.texto.setErrors({ required: true });
      return;
    }
    this.ref.close({ valor: Math.round(Number(this.valor.value) * 100) / 100, texto: this.texto.value.trim() || null });
  }
}
