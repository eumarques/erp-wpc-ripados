import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { senhaForte } from '../../core/validadores';
import { Usuario, UsuariosService } from './usuarios.service';

@Component({
  selector: 'app-senha-temporaria-dialogo',
  imports: [ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Redefinir senha</h2>
    <mat-dialog-content>
      <p class="texto-secundario">
        Defina uma senha temporária para <strong>{{ usuario.nomeCompleto }}</strong>.
        Ele deverá criar uma nova senha no próximo acesso. O bloqueio por tentativas também é removido.
      </p>
      <form id="form-senha" (ngSubmit)="salvar()">
        <mat-form-field class="campo-largo">
          <mat-label>Senha temporária</mat-label>
          <input matInput type="password" [formControl]="senha" autocomplete="new-password" required />
          @if (senha.errors?.['senhaFraca']; as msg) { <mat-error>{{ msg }}</mat-error> }
          @else { <mat-error>Informe a senha temporária.</mat-error> }
        </mat-form-field>
      </form>
      @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-senha" [disabled]="salvando()">Redefinir</button>
    </mat-dialog-actions>
  `,
})
export class SenhaTemporariaDialogo {
  private readonly ref = inject(MatDialogRef<SenhaTemporariaDialogo, boolean>);
  private readonly servico = inject(UsuariosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly usuario = inject<Usuario>(MAT_DIALOG_DATA);

  protected readonly senha = new FormControl('', { nonNullable: true, validators: [Validators.required, senhaForte] });
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected async salvar(): Promise<void> {
    this.senha.markAsTouched();
    if (this.senha.invalid || this.salvando()) return;
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await firstValueFrom(this.servico.redefinirSenha(this.usuario.id, this.senha.value));
      this.snack.open('Senha redefinida.', 'OK', { duration: 4000 });
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
