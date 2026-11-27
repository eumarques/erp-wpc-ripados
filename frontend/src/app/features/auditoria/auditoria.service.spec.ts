import { formatarJson } from './auditoria.service';

describe('formatarJson', () => {
  it('formata JSON válido com indentação', () => {
    expect(formatarJson('{"a":1}')).toBe('{\n  "a": 1\n}');
  });
  it('mostra traço quando vazio', () => {
    expect(formatarJson(null)).toBe('—');
  });
  it('devolve o texto original quando não é JSON', () => {
    expect(formatarJson('texto livre')).toBe('texto livre');
  });
});
