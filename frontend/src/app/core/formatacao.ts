import { Pipe, PipeTransform } from '@angular/core';
import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export const somenteDigitos = (v: string | null | undefined) => (v ?? '').replace(/\D/g, '');

export function formatarDocumento(v: string | null | undefined): string {
  const d = somenteDigitos(v);
  if (d.length === 11) return d.replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, '$1.$2.$3-$4');
  if (d.length === 14) return d.replace(/(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})/, '$1.$2.$3/$4-$5');
  return v ?? '';
}

export function formatarTelefone(v: string | null | undefined): string {
  const d = somenteDigitos(v);
  if (d.length === 11) return d.replace(/(\d{2})(\d{5})(\d{4})/, '($1) $2-$3');
  if (d.length === 10) return d.replace(/(\d{2})(\d{4})(\d{4})/, '($1) $2-$3');
  return v ?? '';
}

@Pipe({ name: 'documento' })
export class DocumentoPipe implements PipeTransform {
  transform(v: string | null | undefined): string { return v?.includes('*') ? v : formatarDocumento(v); }
}

@Pipe({ name: 'telefone' })
export class TelefonePipe implements PipeTransform {
  transform(v: string | null | undefined): string { return formatarTelefone(v); }
}

function cpfValido(d: string): boolean {
  if (d.length !== 11 || /^(\d)\1+$/.test(d)) return false;
  const dig = (n: number) => {
    let s = 0;
    for (let i = 0; i < n; i++) s += Number(d[i]) * (n + 1 - i);
    const r = s % 11;
    return r < 2 ? 0 : 11 - r;
  };
  return dig(9) === Number(d[9]) && dig(10) === Number(d[10]);
}

function cnpjValido(d: string): boolean {
  if (d.length !== 14 || /^(\d)\1+$/.test(d)) return false;
  const dig = (pesos: number[]) => {
    const s = pesos.reduce((acc, p, i) => acc + Number(d[i]) * p, 0);
    const r = s % 11;
    return r < 2 ? 0 : 11 - r;
  };
  return dig([5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]) === Number(d[12])
    && dig([6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]) === Number(d[13]);
}

/** Mesma validação do backend (dígitos verificadores). Vazio é aceito. */
export const documentoValido: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const d = somenteDigitos(c.value);
  if (!d) return null;
  if (d.length === 11) return cpfValido(d) ? null : { documento: 'CPF inválido.' };
  if (d.length === 14) return cnpjValido(d) ? null : { documento: 'CNPJ inválido.' };
  return { documento: 'Informe um CPF (11 dígitos) ou CNPJ (14 dígitos).' };
};

export const telefoneValido: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const d = somenteDigitos(c.value);
  return !d || d.length === 10 || d.length === 11 ? null : { telefone: true };
};

export const UFS = ['AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA', 'PB', 'PR', 'PE',
  'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO'];
