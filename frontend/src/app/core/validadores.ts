import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Mesmas regras do Identity no backend: 10+ caracteres, maiúscula, minúscula e número. */
export const senhaForte: ValidatorFn = (c: AbstractControl): ValidationErrors | null => {
  const v = (c.value as string) ?? '';
  if (!v) return null;
  const erros: string[] = [];
  if (v.length < 10) erros.push('pelo menos 10 caracteres');
  if (!/[A-Z]/.test(v)) erros.push('uma letra maiúscula');
  if (!/[a-z]/.test(v)) erros.push('uma letra minúscula');
  if (!/\d/.test(v)) erros.push('um número');
  return erros.length ? { senhaFraca: 'A senha precisa de ' + erros.join(', ') + '.' } : null;
};

export function camposIguais(a: string, b: string): ValidatorFn {
  return (g: AbstractControl): ValidationErrors | null =>
    g.get(a)?.value === g.get(b)?.value ? null : { diferentes: true };
}
