import { TEXTO_DADOS_CLIENTE } from '../../shared/pedir-dados-cliente';
import { FRETE_PADRAO, calcularCarga, capitalizar, textoFrete } from './calculo-frete';

describe('textoFrete', () => {
  it('usa os dados padrão e omite o que não foi preenchido', () => {
    expect(textoFrete(FRETE_PADRAO)).toBe([
      '🚚 *Cotação de Frete*', '',
      '📤 *Remetente*', '▫️ CNPJ: 69.305.232/0001-54', '▫️ Endereço: Av. Tiradentes, 777 – Londrina/PR', '',
      '📦 *Mercadoria*', '▫️ Quantidade: 16 peças', '▫️ Volumes: 1 caixa', '▫️ Peso Total: 33 kg',
      '▫️ Medidas por Volume: 23 cm (alt.) × 18 cm (larg.) × 2,90 m (comp.)', '▫️ Valor da Nota: a informar', '',
      '💰 *Frete Pago Por:* Cliente – Destinatário (FOB)', '',
      'Aguardo a cotação. Obrigado! 🙏',
    ].join('\n'));
  });

  it('carga: 16 peças por caixa, 2 kg por peça + 1 kg por caixa', () => {
    expect(calcularCarga(16)).toEqual({ volumes: 1, pesoKg: 33 });
    expect(calcularCarga(25)).toEqual({ volumes: 2, pesoKg: 52 });
    expect(calcularCarga(32)).toEqual({ volumes: 2, pesoKg: 66 });
    expect(calcularCarga(1)).toEqual({ volumes: 1, pesoKg: 3 });
    expect(calcularCarga(0)).toBeNull();
  });

  it('preenche destino e valor da nota', () => {
    const t = textoFrete({ ...FRETE_PADRAO, cnpjDestino: '12.345.678/0001-90', cidadeDestino: 'Maringá/PR', valorNota: 1051.4 });
    expect(t).toContain('📥 *Destinatário*\n▫️ CNPJ: 12.345.678/0001-90\n▫️ Cidade: Maringá/PR');
    expect(t).toContain('▫️ Valor da Nota: R$ 1.051,40');
    expect(textoFrete({ ...FRETE_PADRAO, quemPaga: 'Loja' })).toContain('💰 *Frete Pago Por:* Remetente (CIF)');
  });

  it('capitaliza a cidade destino', () => {
    expect(capitalizar('arapongas')).toBe('Arapongas');
    expect(capitalizar('  SÃO JOSÉ DOS PINHAIS/pr ')).toBe('São José dos Pinhais/PR');
    expect(capitalizar('rio de janeiro - rj')).toBe('Rio de Janeiro - RJ');
  });

  it('mensagem de pedido de dados tem os campos para o cliente preencher', () => {
    for (const campo of ['Nome / Razão Social', 'CPF / CNPJ', 'Inscrição Estadual', 'Telefone', 'E-mail', 'CEP', 'Rua',
      'Número', 'Complemento', 'Bairro', 'Cidade / UF'])
      expect(TEXTO_DADOS_CLIENTE).toContain(campo);
    expect(TEXTO_DADOS_CLIENTE.split('\n').length).toBeGreaterThan(8);
  });
});
