import { Component, input } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { UFS } from '../core/formatacao';

export interface Endereco {
  cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null;
  bairro: string | null; cidade: string | null; uf: string | null;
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

/** Campos de endereço reutilizados em clientes e fornecedores. */
@Component({
  selector: 'app-endereco-campos',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  template: `
    <div class="grade" [formGroup]="grupo()">
      <mat-form-field class="cep"><mat-label>CEP</mat-label>
        <input matInput formControlName="cep" inputmode="numeric" maxlength="9" autocomplete="postal-code" />
        <mat-error>CEP com 8 dígitos.</mat-error>
      </mat-form-field>
      <mat-form-field class="logradouro"><mat-label>Logradouro</mat-label>
        <input matInput formControlName="logradouro" autocomplete="address-line1" />
      </mat-form-field>
      <mat-form-field class="numero"><mat-label>Número</mat-label><input matInput formControlName="numero" /></mat-form-field>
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
    @media (max-width: 599px) { .grade { grid-template-columns: 1fr 1fr; } .grade > * { grid-column: span 2 !important; }
      .numero, .uf { grid-column: span 1 !important; } }
  `,
})
export class EnderecoCampos {
  readonly grupo = input.required<FormGroup>();
  protected readonly ufs = UFS;
}
