import { descreverEmCaixas } from './produtos.service';

describe('descreverEmCaixas', () => {
  it('divide em caixas e peças avulsas', () => {
    expect(descreverEmCaixas(560, 16)).toBe('35 cx');
    expect(descreverEmCaixas(35, 16)).toBe('2 cx + 3 un avulsas');
    expect(descreverEmCaixas(1, 16)).toBe('1 un avulsa');
  });
  it('não descreve sem caixa definida ou sem saldo', () => {
    expect(descreverEmCaixas(10, null)).toBeNull();
    expect(descreverEmCaixas(0, 16)).toBeNull();
  });
});
