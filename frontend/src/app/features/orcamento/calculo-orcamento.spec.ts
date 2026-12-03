import { calcularOrcamento, pecasNaPlaca, sobraAcabamento, textoOrcamento, validadeAte } from './calculo-orcamento';

const base = { cliente: '', larguraM: 2, alturaM: 2, precoPlaca: 69.9, precoPresilha: 1.3 };
const hoje = new Date(2026, 11, 1); // 01/12/2026

describe('calcularOrcamento', () => {
  it('reproduz o exemplo: 200 cm × 2,00 m = 13 + 10% = 14 placas, R$ 1.051,40', () => {
    const r = calcularOrcamento(base)!;
    expect(r.placasInstalacao).toBe(13);
    expect(r.placasExtras).toBe(1);
    expect(r.totalPlacas).toBe(14);
    expect(r.totalPresilhas).toBe(56);
    expect(r.valorPlacas).toBe(978.6);
    expect(r.valorPresilhas).toBe(72.8);
    expect(r.total).toBe(1051.4);
  });

  it('sobra de acabamento: 10% arredondado, mínimo 1 placa', () => {
    expect(sobraAcabamento(4)).toBe(1);
    expect(sobraAcabamento(13)).toBe(1);
    expect(sobraAcabamento(15)).toBe(2);
    expect(sobraAcabamento(30)).toBe(3);
  });

  it('placas = largura ÷ 0,16 arredondado para cima', () => {
    expect(calcularOrcamento({ ...base, larguraM: 0.64 })!.placasInstalacao).toBe(4); // exato
    expect(calcularOrcamento({ ...base, larguraM: 0.65 })!.placasInstalacao).toBe(5);
    expect(calcularOrcamento({ ...base, larguraM: 3 })!.placasInstalacao).toBe(19);   // 18,75
  });

  it('altura de até 1,45 m corta a placa ao meio: 3,25 × 1,10 = 21 peças em 11 placas (+1)', () => {
    const r = calcularOrcamento({ ...base, larguraM: 3.25, alturaM: 1.1 })!;
    expect(r.pecasPorPlaca).toBe(2);
    expect(r.pecas).toBe(21);
    expect(r.placasInstalacao).toBe(11);
    expect(r.totalPlacas).toBe(12);
    expect(calcularOrcamento({ ...base, alturaM: 1.45 })!.pecasPorPlaca).toBe(2);
    expect(calcularOrcamento({ ...base, alturaM: 1.46 })!.pecasPorPlaca).toBe(1);
  });

  it('altura baixa rende várias peças por placa: 60 cm = 4 peças, sobra 50 cm', () => {
    const r = calcularOrcamento({ ...base, alturaM: 0.6 })!; // 2 m de largura = 13 peças
    expect(r.pecasPorPlaca).toBe(4);
    expect(r.sobraPorPlacaCm).toBe(50);
    expect(r.pecas).toBe(13);
    expect(r.placasInstalacao).toBe(4); // 13 ÷ 4 = 3,25 → 4 placas (antes contava 7)
    expect(r.totalPlacas).toBe(5);       // + 10% de acabamento (mínimo 1)
    expect(pecasNaPlaca(0.7)).toBe(4);   // 2,80 m
    expect(pecasNaPlaca(0.96)).toBe(3);
    expect(pecasNaPlaca(1)).toBe(2);
    expect(pecasNaPlaca(2.55)).toBe(1);
    expect(pecasNaPlaca(3.2)).toBe(1);
    expect(calcularOrcamento(base)!.sobraPorPlacaCm).toBe(90); // 2,00 m → sobra 90 cm
    const e60 = { ...base, alturaM: 0.6 };
    expect(textoOrcamento(e60, calcularOrcamento(e60)!)).toContain('* Total: 5 placas\n* 4 pedaços de 60 cm\n* Sobra de 50 cm\n');
    const e145 = { ...base, alturaM: 1.45 };
    expect(textoOrcamento(e145, calcularOrcamento(e145)!)).toContain('* 2 pedaços de 1,45 m\n* Sem sobra');
  });

  it('por quantidade: placas direto, sem medidas e sem sobra', () => {
    const e = { ...base, quantidadePlacas: 6, cor: 'Imbuia (ZB-436)' };
    const r = calcularOrcamento(e)!;
    expect(r.totalPlacas).toBe(6);
    expect(r.total).toBe(450.6); // 6 × 69,90 + 24 × 1,30
    const texto = textoOrcamento(e, r, hoje);
    expect(texto).not.toContain('Medidas da parede');
    expect(texto).toContain('📦 Material:\n\n* Cor: Imbuia (ZB-436)\n* Total: 6 placas');
    expect(calcularOrcamento({ ...e, quantidadePlacas: 0 })).toBeNull();
  });

  it('medidas inválidas não calculam', () => {
    expect(calcularOrcamento({ ...base, larguraM: 0 })).toBeNull();
  });

  it('validade: hoje + 5 dias, virando o mês', () => {
    expect(validadeAte(new Date(2026, 10, 28)).toDateString()).toBe(new Date(2026, 11, 3).toDateString());
  });

  it('texto completo segue o modelo, sem expor a sobra', () => {
    expect(textoOrcamento(base, calcularOrcamento(base)!, hoje)).toBe([
      '✨ ORÇAMENTO – RIPADOS WPC PREMIUM', '',
      '📐 Medidas da parede:', '', '* Largura: 200 cm', '* Altura: 2,00 m', '',
      '📦 Material:', '', '* Total: 14 placas', '* 1 pedaço de 2,00 m', '* Sobra de 90 cm', '',
      '💰 Placas WPC:', '', '* Preço: 14 × R$ 89,90 = ~R$ 1.258,60~', '* 🔥 Black Friday: R$ 978,60', '* Você economiza: R$ 280,00', '',
      '🔧 Presilhas de fixação:', '* Total: R$ 72,80', '',
      '━━━━━━━━━━━━━━', '', '💵 TOTAL DO ORÇAMENTO: R$ 1.051,40', '',
      '💳 Formas de pagamento:', '', '* PIX', '* Parcelamos no cartão 💳 (Sujeito a taxa)', '',
      '⏳ Prazo de validade: 5 dias (válido somente até 06/12/2026)', '',
      'Agradecemos pela preferência! 😊',
    ].join('\n'));
  });

  it('com cliente e cor, as linhas aparecem; sem desconto, só o preço', () => {
    const e = { ...base, cliente: 'Maria', cor: 'Branco Polar (1101)', precoPlaca: 89.9 };
    const texto = textoOrcamento(e, calcularOrcamento(e)!, hoje);
    expect(texto).toContain('👤 Cliente: Maria');
    expect(texto).toContain('* Cor: Branco Polar (1101)');
    expect(texto).toContain('* Preço: 14 × R$ 89,90 = R$ 1.258,60');
    expect(texto).not.toContain('Black Friday');
  });
  it('sem presilhas: cota somente as placas e omite o bloco', () => {
    const e = { ...base, comPresilhas: false };
    const r = calcularOrcamento(e)!;
    expect(r.totalPresilhas).toBe(0);
    expect(r.valorPresilhas).toBe(0);
    expect(r.total).toBe(978.6);
    const texto = textoOrcamento(e, r, hoje);
    expect(texto).not.toContain('Presilhas');
    expect(texto).toContain('💵 TOTAL DO ORÇAMENTO: R$ 978,60');
  });
});
