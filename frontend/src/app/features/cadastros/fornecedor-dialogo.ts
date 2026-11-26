import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { documentoValido, formatarDocumento, formatarTelefone, somenteDigitos, telefoneValido } from '../../core/formatacao';
import { mensagemErro } from '../../core/http/erros';
import { EnderecoCampos, grupoEndereco } from '../../shared/endereco-campos';
import { CadastrosService, Fornecedor, enderecoParaApi } from './cadastros.service';

@Component({
  selector: 'app-fornecedor-dialogo',
  imports: [ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatProgressBarModule,
    MatSlideToggleModule, EnderecoCampos],
  template: `
    <h2 mat-dialog-title>{{ id ? 'Editar fornecedor' : 'Novo fornecedor' }}</h2>
    <mat-dialog-content>
      @if (carregando()) { <mat-progress-bar mode="indeterminate" /> }
      <form [formGroup]="form" id="form-fornecedor" (ngSubmit)="salvar()" novalidate>
        <div class="linha-campos">
          <mat-form-field><mat-label>Razão social</mat-label><input matInput formControlName="razaoSocial" required />
            <mat-error>Informe a razão social.</mat-error></mat-form-field>
          <mat-form-field><mat-label>Nome fantasia</mat-label><input matInput formControlName="nomeFantasia" /></mat-form-field>
        </div>
        <div class="linha-campos">
          <mat-form-field><mat-label>CNPJ / CPF</mat-label>
            <input matInput formControlName="documento" inputmode="numeric" maxlength="18" (blur)="formatar('documento')" />
            <mat-error>{{ form.controls.documento.errors?.['documento'] }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Telefone</mat-label>
            <input matInput formControlName="telefone" type="tel" maxlength="16" (blur)="formatar('telefone')" />
            <mat-error>DDD + número (10 ou 11 dígitos).</mat-error></mat-form-field>
          <mat-form-field><mat-label>E-mail</mat-label><input matInput formControlName="email" type="email" />
            <mat-error>E-mail inválido.</mat-error></mat-form-field>
        </div>
        <h3>Endereço</h3>
        <app-endereco-campos [grupo]="endereco" />
        <mat-form-field class="campo-largo"><mat-label>Observações</mat-label>
          <textarea matInput formControlName="observacoes" rows="2" maxlength="1000" placeholder="Prazo de entrega, condições, contato"></textarea>
        </mat-form-field>
        @if (id) { <mat-slide-toggle formControlName="ativo">Fornecedor ativo</mat-slide-toggle> }
        @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-fornecedor" [disabled]="salvando() || carregando()">Salvar</button>
    </mat-dialog-actions>
  `,
  styles: `form { padding-top: 8px; } h3 { font-size: 14px; font-weight: 600; margin: 4px 0 8px; }`,
})
export class FornecedorDialogo implements OnInit {
  private readonly ref = inject(MatDialogRef<FornecedorDialogo, Fornecedor>);
  private readonly servico = inject(CadastrosService);
  private readonly snack = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);
  protected readonly id = inject<string | null>(MAT_DIALOG_DATA);
  protected readonly carregando = signal(!!this.id);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    razaoSocial: ['', [Validators.required, Validators.maxLength(150)]],
    nomeFantasia: ['', Validators.maxLength(150)],
    documento: ['', documentoValido],
    telefone: ['', telefoneValido],
    email: ['', [Validators.email, Validators.maxLength(150)]],
    observacoes: ['', Validators.maxLength(1000)],
    ativo: [true],
  });
  protected readonly endereco = grupoEndereco(this.fb);

  async ngOnInit(): Promise<void> {
    if (!this.id) return;
    try {
      const f = await firstValueFrom(this.servico.fornecedor(this.id));
      this.form.patchValue({
        razaoSocial: f.razaoSocial, nomeFantasia: f.nomeFantasia ?? '', documento: formatarDocumento(f.documento),
        telefone: formatarTelefone(f.telefone), email: f.email ?? '', observacoes: f.observacoes ?? '', ativo: f.ativo,
      });
      this.endereco.patchValue(f.endereco);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  protected formatar(campo: 'documento' | 'telefone'): void {
    const c = this.form.controls[campo];
    c.setValue(campo === 'documento' ? formatarDocumento(c.value) : formatarTelefone(c.value));
  }

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    this.endereco.markAllAsTouched();
    if (this.form.invalid || this.endereco.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    const dados = {
      razaoSocial: v.razaoSocial.trim(), nomeFantasia: v.nomeFantasia.trim() || null, documento: somenteDigitos(v.documento) || null,
      telefone: somenteDigitos(v.telefone) || null, email: v.email.trim() || null, observacoes: v.observacoes.trim() || null,
      ativo: v.ativo, endereco: enderecoParaApi(this.endereco.getRawValue()),
    };
    this.salvando.set(true);
    this.erro.set(null);
    try {
      const f = await firstValueFrom(this.id ? this.servico.atualizarFornecedor(this.id, dados) : this.servico.criarFornecedor(dados));
      this.snack.open(this.id ? 'Fornecedor atualizado.' : 'Fornecedor cadastrado.', 'OK', { duration: 4000 });
      this.ref.close(f);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
