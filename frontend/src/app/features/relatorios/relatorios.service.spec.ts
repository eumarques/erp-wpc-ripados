import { variacao } from './relatorios.service';

describe('variação percentual do painel', () => {
  it('calcula alta e queda com uma casa decimal', () => {
    expect(variacao(1200, 1000)).toBe(20);
    expect(variacao(750, 1000)).toBe(-25);
    expect(variacao(1001, 3000)).toBe(-66.6);
  });

  it('sem base anterior não inventa percentual', () => {
    expect(variacao(500, 0)).toBeNull();
    expect(variacao(0, 0)).toBe(0);
  });
});
