import { Directive, ElementRef, effect, inject, input, untracked } from '@angular/core';
import { NgControl } from '@angular/forms';
import { somenteDigitos } from './formatacao';

/** cpf/cnpj: fixos; documento: CPF até 11 dígitos, CNPJ acima disso. */
export type TipoMascara = 'cep' | 'cpf' | 'cnpj' | 'documento' | 'telefone';

const CPF = '###.###.###-##';
const CNPJ = '##.###.###/####-##';

/** Encaixa os dígitos no padrão (# = dígito); separadores só aparecem quando há dígito depois deles. */
function encaixar(digitos: string, padrao: string): string {
  let saida = '';
  let i = 0;
  for (const ch of padrao) {
    if (i >= digitos.length) break;
    saida += ch === '#' ? digitos[i++] : ch;
  }
  return saida;
}

/** Aplica a máscara progressivamente (enquanto digita): "1198" → "(11) 98". */
export function mascarar(valor: string | null | undefined, tipo: TipoMascara): string {
  const d = somenteDigitos(valor);
  switch (tipo) {
    case 'cep': return encaixar(d, '#####-###');
    case 'cpf': return encaixar(d, CPF);
    case 'cnpj': return encaixar(d, CNPJ);
    case 'documento': return encaixar(d, d.length > 11 ? CNPJ : CPF);
    case 'telefone': return encaixar(d, d.length > 10 ? '(##) #####-####' : '(##) ####-####');
  }
}

/**
 * Máscara de digitação: <input appMascara="telefone">. Funciona com formControlName e ngModel.
 * Mantém o cursor no mesmo dígito ao editar no meio do texto. Sem tipo (null), não faz nada.
 */
@Directive({ selector: 'input[appMascara]' })
export class Mascara {
  readonly appMascara = input<TipoMascara | null>(null);
  private readonly el = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;
  private readonly controle = inject(NgControl, { optional: true, self: true });

  constructor() {
    // Captura: roda antes do ValueAccessor do Angular, que então lê o valor já formatado.
    this.el.addEventListener('input', () => this.formatar(), true);
    // Troca de tipo (ex.: CPF → CNPJ) reformata o que já foi digitado.
    effect(() => {
      const tipo = this.appMascara();
      untracked(() => {
        if (!tipo || !this.el.value) return;
        const f = mascarar(this.el.value, tipo);
        if (f === this.el.value) return;
        if (this.controle?.control) this.controle.control.setValue(f);
        else this.el.value = f;
      });
    });
  }

  private formatar(): void {
    const tipo = this.appMascara();
    if (!tipo) return;
    const atual = this.el.value;
    const f = mascarar(atual, tipo);
    if (f === atual) return;
    // Quantos dígitos havia antes do cursor: o cursor volta para depois do mesmo dígito.
    const digitosAntes = somenteDigitos(atual.slice(0, this.el.selectionStart ?? atual.length)).length;
    this.el.value = f;
    let pos = 0;
    for (let n = 0; pos < f.length && n < digitosAntes; pos++) if (/\d/.test(f[pos])) n++;
    if (document.activeElement === this.el) this.el.setSelectionRange(pos, pos);
  }
}
