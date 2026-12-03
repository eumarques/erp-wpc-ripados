export type PagadorFrete = 'Cliente' | 'Loja';

export interface DadosFrete {
  cnpjRemetente: string;
  cidadeRemetente: string;
  cnpjDestino: string;
  cidadeDestino: string;
  quantidadePecas: number | null;
  pesoKg: number | null;
  volumes: number | null;
  valorNota: number | null;
  quemPaga: PagadorFrete;
  alturaCm: number | null;
  larguraCm: number | null;
  comprimentoM: number | null;
}

export const PECAS_POR_CAIXA = 16;
export const PESO_PECA_KG = 2;
/** Embalagem: 16 peças × 2 kg = 32 kg, a caixa fechada pesa 33 kg. */
export const PESO_CAIXA_KG = 1;

/** Volumes (caixas de 16 peças) e peso total: 25 peças = 2 volumes e 52 kg. */
export function calcularCarga(pecas: number): { volumes: number; pesoKg: number } | null {
  const n = Math.floor(Number(pecas));
  if (!(n > 0)) return null;
  const volumes = Math.ceil(n / PECAS_POR_CAIXA);
  return { volumes, pesoKg: n * PESO_PECA_KG + volumes * PESO_CAIXA_KG };
}

/** Dados padrão da loja para cotar frete (remetente fixo, um volume de placas). */
export const FRETE_PADRAO: DadosFrete = {
  cnpjRemetente: '69.305.232/0001-54',
  cidadeRemetente: 'Av. Tiradentes, 777 – Londrina/PR',
  cnpjDestino: '',
  cidadeDestino: '',
  quantidadePecas: 16,
  pesoKg: 33,
  volumes: 1,
  valorNota: null,
  quemPaga: 'Cliente',
  alturaCm: 23,
  larguraCm: 18,
  comprimentoM: 2.9,
};

const moeda = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }).replace(/[  ]/g, ' ');
const num = (v: number, casas = 0) =>
  v.toLocaleString('pt-BR', { minimumFractionDigits: casas, maximumFractionDigits: Math.max(casas, 2) });
const tem = (v: number | null): v is number => v != null && Number(v) > 0;
const plural = (n: number, um: string, varios: string) => `${num(n)} ${n === 1 ? um : varios}`;

/** Bloco com título em negrito (WhatsApp: *texto*); linhas vazias são omitidas e bloco sem linhas some. */
function bloco(titulo: string, linhas: (string | null)[]): string[] {
  const validas = linhas.filter((l): l is string => !!l);
  return validas.length ? [titulo, ...validas, ''] : [];
}
const campo = (rotulo: string, valor: string | null | undefined) => (valor?.trim() ? `▫️ ${rotulo}: ${valor.trim()}` : null);

const MINUSCULAS = new Set(['de', 'da', 'do', 'das', 'dos', 'e']);
/** "arapongas - pr" → "Arapongas - PR": primeira letra maiúscula (exceto de/da/do/e) e UF em maiúsculas. */
export function capitalizar(texto: string): string {
  const partes = texto.trim().toLocaleLowerCase('pt-BR').split(/(\s+|\/|-)/);
  // UF: última palavra com 2 letras vinda depois de "/" ou "-" (ex.: "/pr", "- rj").
  const posUf = partes.length - 1;
  const temUf = /^[a-z]{2}$/.test(partes[posUf]) && partes.slice(0, posUf).some(p => p === '/' || p === '-');
  return partes.map((p, i) => {
    if (temUf && i === posUf) return p.toUpperCase();
    if (i > 0 && MINUSCULAS.has(p)) return p;
    return p.charAt(0).toLocaleUpperCase('pt-BR') + p.slice(1);
  }).join('');
}

/** Texto da cotação para enviar à transportadora (formatado para WhatsApp). */
export function textoFrete(d: DadosFrete): string {
  const medidas = [
    tem(d.alturaCm) ? `${num(d.alturaCm)} cm (alt.)` : null,
    tem(d.larguraCm) ? `${num(d.larguraCm)} cm (larg.)` : null,
    tem(d.comprimentoM) ? `${num(d.comprimentoM, 2)} m (comp.)` : null,
  ].filter(Boolean).join(' × ');
  const pagador = d.quemPaga === 'Cliente' ? 'Cliente – Destinatário (FOB)' : 'Remetente (CIF)';
  return [
    '🚚 *Cotação de Frete*', '',
    ...bloco('📤 *Remetente*', [campo('CNPJ', d.cnpjRemetente), campo('Endereço', d.cidadeRemetente)]),
    ...bloco('📥 *Destinatário*', [campo('CNPJ', d.cnpjDestino), campo('Cidade', capitalizar(d.cidadeDestino))]),
    ...bloco('📦 *Mercadoria*', [
      campo('Quantidade', tem(d.quantidadePecas) ? plural(d.quantidadePecas, 'peça', 'peças') : null),
      campo('Volumes', tem(d.volumes) ? plural(d.volumes, 'caixa', 'caixas') : null),
      campo('Peso Total', tem(d.pesoKg) ? `${num(d.pesoKg)} kg` : null),
      campo('Medidas por Volume', medidas),
      campo('Valor da Nota', tem(d.valorNota) ? moeda(d.valorNota) : 'a informar'),
    ]),
    `💰 *Frete Pago Por:* ${pagador}`, '',
    'Aguardo a cotação. Obrigado! 🙏',
  ].join('\n');
}
