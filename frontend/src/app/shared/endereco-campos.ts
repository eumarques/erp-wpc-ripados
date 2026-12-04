import { Component, ElementRef, inject, input, signal, viewChild } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { UFS } from '../core/formatacao';
import { Mascara } from '../core/mascara';

export interface Endereco {
  cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null;
  bairro: string | null; cidade: string | null; uf: string | null;
}

/** Endereço devolvido pela consulta de CEP da API (ViaCEP). */
export interface EnderecoCep {
  cep: string; logradouro: string | null; bairro: string | null; cidade: string | null; uf: string | null; codigoIbge: string | null;
}

export function grupoEndereco(fb: FormBuilder, e?: Partial<Endereco> | null): FormGroup {
  return fb.group({
    cep: [e?.cep ?? '', [Validators.pattern(/^\d{5}-?\d{3}$/)]],
    logradouro: [e?.logradouro ?? '', Validators.maxLength(150)],
    numero: [e?.numero ?? '', Validators.maxLength(20)],
    complemento: [e?.complemento ?? '', Validators.maxLength(100)],
    bairro: [e?.bairro ?? '', Validators.maxLength(100)],
    cidade: [e?.cidade ?? '', Validators.maxLength(100)],
    uf: [e?.uf ?? null],
  });
}

/** Formata 8 dígitos como 00000-000. */
export const formatarCep = (d: string) => (d.length === 8 ? `${d.slice(0, 5)}-${d.slice(5)}` : d);

/** Campos de endereço reutilizados em clientes e fornecedores. Ao completar o CEP, preenche rua, bairro, cidade e UF. */
@Component({
  selector: 'app-endereco-campos',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule, MatSelectModule, Mascara],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <mat-form-field class="cep"><mat-label>CEP</mat-label>
        <input matInput formControlName="cep" inputmode="numeric" maxlength="9" autocomplete="postal-code" appMascara="cep"
               placeholder="00000-000"
               (input)="aoDigitarCep()" (blur)="aoDigitarCep()" />
        @if (buscando()) { <mat-spinner matSuffix diameter="18" aria-label="Buscando CEP" /> }
        @if (aviso()) { <mat-hint role="status">{{ aviso() }}</mat-hint> } @else { <mat-hint>Preenche o endereço sozinho</mat-hint> }
        <mat-error>CEP com 8 dígitos.</mat-error>
      </mat-form-field>
      <mat-form-field class="logradouro"><mat-label>Logradouro</mat-label>
        <input matInput formControlName="logradouro" autocomplete="address-line1" />
      </mat-form-field>
      <mat-form-field class="numero"><mat-label>Número</mat-label><input #numero matInput formControlName="numero" /></mat-form-field>
      <mat-form-field class="complemento"><mat-label>Complemento</mat-label><input matInput formControlName="complemento" /></mat-form-field>
      <mat-form-field class="bairro"><mat-label>Bairro</mat-label><input matInput formControlName="bairro" /></mat-form-field>
      <mat-form-field class="cidade"><mat-label>Cidade</mat-label>
        <input matInput formControlName="cidade" autocomplete="address-level2" />
      </mat-form-field>
      <mat-form-field class="uf"><mat-label>UF</mat-label>
        <mat-select formControlName="uf">
          <mat-option [value]="null">—</mat-option>
          @for (u of ufs; track u) { <mat-option [value]="u">{{ u }}</mat-option> }
        </mat-select>
      </mat-form-field>
    </div>
  `,
  styles: `
    .grade { display: grid; grid-template-columns: repeat(6, 1fr); gap: 0 12px; }
    .cep { grid-column: span 2; } .logradouro { grid-column: span 4; }
    .numero { grid-column: span 1; } .complemento { grid-column: span 2; } .bairro { grid-column: span 3; }
    .cidade { grid-column: span 5; } .uf { grid-column: span 1; }
    mat-spinner { margin-right: 8px; }
    @media (max-width: 599px) { .grade { grid-template-columns: 1fr 1fr; } .grade > * { grid-column: span 2 !important; }
      .numero, .uf { grid-column: span 1 !important; } }
  `,
})
export class EnderecoCampos {
  private readonly http = inject(HttpClient);
  readonly grupo = input.required<FormGroup>();
  protected readonly ufs = UFS;
  protected readonly buscando = signal(false);
  protected readonly aviso = signal<string | null>(null);
  private readonly campoNumero = viewChild<ElementRef<HTMLInputElement>>('numero');
  /** Último CEP consultado: evita repetir a busca (input + blur) e sobrescrever o que o usuário corrigiu. */
  private ultimoCep = '';

  protected async aoDigitarCep(): Promise<void> {
    const controle = this.grupo().controls['cep'];
    const digitos = String(controle.value ?? '').replace(/\D/g, '');
    if (digitos.length !== 8) { this.aviso.set(null); return; }
    if (controle.value !== formatarCep(digitos)) controle.setValue(formatarCep(digitos));
    if (digitos === this.ultimoCep) return;
    this.ultimoCep = digitos;
    this.buscando.set(true);
    this.aviso.set(null);
    try {
      const e = await firstValueFrom(this.http.get<EnderecoCep>(`/api/cep/${digitos}`));
      if (this.ultimoCep !== digitos) return; // o usuário já trocou o CEP
      this.grupo().patchValue({ logradouro: e.logradouro ?? '', bairro: e.bairro ?? '', cidade: e.cidade ?? '', uf: e.uf });
      // CEP geral da cidade vem sem rua: o usuário completa.
      this.aviso.set(e.logradouro ? null : 'CEP da cidade: informe rua e bairro.');
      this.campoNumero()?.nativeElement.focus();
    } catch (erro) {
      this.ultimoCep = '';
      this.aviso.set(erro instanceof HttpErrorResponse && erro.status === 404
        ? 'CEP não encontrado. Confira ou preencha à mão.'
        : 'Não foi possível buscar o CEP agora. Preencha à mão.');
    } finally {
      this.buscando.set(false);
    }
  }
}
