import { dataIso, parametros } from './pagina';

describe('parametros', () => {
  it('ignora valores vazios e converte os demais em texto', () => {
    const p = parametros({ busca: '', categoriaId: null, ativo: false, pagina: 2, de: undefined });
    expect(p.keys()).toEqual(['ativo', 'pagina']);
    expect(p.get('ativo')).toBe('false');
    expect(p.get('pagina')).toBe('2');
  });
});

describe('dataIso', () => {
  it('usa a data local, sem deslocar o dia pelo fuso', () => {
    expect(dataIso(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
    expect(dataIso(null)).toBeNull();
  });
});
