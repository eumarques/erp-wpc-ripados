import { FormControl } from '@angular/forms';
import { senhaForte } from './validadores';
import { agruparPermissoes } from './auth/permissoes';

describe('senhaForte', () => {
  const validar = (v: string) => senhaForte(new FormControl(v));

  it('aceita senha que atende às regras do backend', () => {
    expect(validar('SenhaForte123')).toBeNull();
  });

  it('rejeita senha curta ou sem os tipos de caractere exigidos', () => {
    expect(validar('Abc123')).not.toBeNull();
    expect(validar('senhafraca123')).not.toBeNull();
    expect(validar('SENHAFRACA123')).not.toBeNull();
    expect(validar('SenhaSemNumero')).not.toBeNull();
  });
});

describe('agruparPermissoes', () => {
  it('agrupa por módulo mantendo a ordem do catálogo', () => {
    const grupos = agruparPermissoes(['Vendas.Realizar', 'Vendas.Cancelar', 'Usuarios.Gerenciar']);
    expect(grupos.map(g => g.modulo)).toEqual(['Vendas', 'Usuários']);
    expect(grupos[0].permissoes.map(p => p.rotulo)).toEqual(['Realizar vendas (PDV)', 'Cancelar vendas']);
  });
});
