import { FormControl } from '@angular/forms';
import { documentoValido, formatarDocumento, formatarTelefone, telefoneValido } from './formatacao';

describe('formatação e validação de documentos', () => {
  const doc = (v: string) => documentoValido(new FormControl(v));

  it('aceita CPF/CNPJ válidos e vazio', () => {
    expect(doc('529.982.247-25')).toBeNull();
    expect(doc('11.222.333/0001-81')).toBeNull();
    expect(doc('')).toBeNull();
  });

  it('rejeita dígito verificador errado, repetidos e tamanhos inválidos', () => {
    expect(doc('529.982.247-24')).toEqual({ documento: 'CPF inválido.' });
    expect(doc('111.111.111-11')).not.toBeNull();
    expect(doc('11.222.333/0001-80')).toEqual({ documento: 'CNPJ inválido.' });
    expect(doc('1234')).not.toBeNull();
  });

  it('formata documento e telefone', () => {
    expect(formatarDocumento('52998224725')).toBe('529.982.247-25');
    expect(formatarDocumento('11222333000181')).toBe('11.222.333/0001-81');
    expect(formatarTelefone('11988887777')).toBe('(11) 98888-7777');
    expect(formatarTelefone('1133334444')).toBe('(11) 3333-4444');
    expect(telefoneValido(new FormControl('119888'))).not.toBeNull();
  });
});
