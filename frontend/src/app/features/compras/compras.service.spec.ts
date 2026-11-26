import { previaParcelas } from './compras.service';

describe('prévia de parcelas da compra', () => {
  it('fecha o total com os centavos na primeira parcela', () => {
    const p = previaParcelas(1000, 3, new Date(2026, 0, 15));
    expect(p.map(x => x.valor)).toEqual([333.34, 333.33, 333.33]);
    expect(p.reduce((s, x) => s + x.valor, 0)).toBeCloseTo(1000, 2);
  });

  it('vence mês a mês respeitando o último dia do mês', () => {
    const p = previaParcelas(300, 2, new Date(2026, 0, 31));
    expect(p[1].vencimento?.getDate()).toBe(28);
    expect(p[1].vencimento?.getMonth()).toBe(1);
  });
});
