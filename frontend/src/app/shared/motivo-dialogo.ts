import { Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface MotivoDialogoDados { titulo: string; mensagem: string; confirmar: string; perigo?: boolean; }

/** Confirmação de ação sensível com motivo obrigatório (registrado na auditoria). Retorna o motivo. */
@Component({
  selector: 'app-motivo-dialogo',
  imports: [ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ d.titulo }}</h2>
    <mat-dialog-content>
      <p>{{ d.mensagem }}</p>
      <form id="form-motivo" (ngSubmit)="confirmar()">
        <mat-form-field class="campo-largo">
          <mat-label>Motivo</mat-label>
          <textarea matInput [formControl]="motivo" rows="2" maxlength="500" required cdkFocusInitial></textarea>
          <mat-error>Informe o motivo (mínimo 5 caracteres).</mat-error>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Voltar</button>
      <button mat-flat-button type="submit" form="form-motivo" [class.botao-perigo]="d.perigo">{{ d.confirmar }}</button>
    </mat-dialog-actions>
  `,
  styles: `p { margin-top: 0; } form { min-width: min(420px, 80vw); }`,
})
export class MotivoDialogo {
  protected readonly d = inject<MotivoDialogoDados>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<MotivoDialogo, string>);
  protected readonly motivo = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(5)] });

  protected confirmar(): void {
    this.motivo.markAsTouched();
    if (this.motivo.valid && this.motivo.value.trim().length >= 5) this.ref.close(this.motivo.value.trim());
  }
}
