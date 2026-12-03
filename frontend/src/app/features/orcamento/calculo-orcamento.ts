/** Medidas fixas das placas de ripado WPC. */
export const ALTURA_PLACA_M = 2.9;
export const LARGURA_PLACA_M = 0.16;
export const PRESILHAS_POR_PLACA = 4;
/** Código (SKU) do produto presilha. */
export const CODIGO_PRESILHA = 'PRESILHA';
/** Sobra para acabamento somada às placas da parede (não aparece na mensagem ao cliente). */
export const SOBRA_ACABAMENTO_PERCENTUAL = 10;
export const DIAS_VALIDADE = 5;

/** Preço "de" da placa mostrado no orçamento (Black Friday: de R$ 89,90 pelo preço praticado). */
export const PRECO_ORIGINAL_PLACA = 89.9;

export interface EntradaOrcamento {
  cliente: string;
  larguraM: number;
  alturaM: number;
  /** Quando informado (> 0), o cliente já definiu quantas placas quer: ignora medidas e sobra. */
  quantidadePlacas?: number | null;
  precoPlaca: number;
  precoPresilha: number;
  /** false: cliente não precisa de presilhas — cota somente as placas. Padrão: true. */
  comPresilhas?: boolean;
  cor?: string | null;
}

export interface ResultadoOrcamento {
  /** Peças na parede: largura ÷ 0,16, arredondado para cima. */
  pecas: number;
  /** Quantas peças da altura da parede saem de uma placa de 2,90 m (ex.: 60 cm → 4). */
  pecasPorPlaca: number;
  /** Sobra de cada placa após os cortes, em cm (ex.: 60 cm → 50 cm). 0 quando a placa vai inteira. */
  sobraPorPlacaCm: number;
  placasInstalacao: number;
  /** Sobra de acabamento (10%, mínimo 1) — uso interno. */
  placasExtras: number;
  totalPlacas: number;
  totalPresilhas: number;
  valorPlacas: number;
  valorPresilhas: number;
  total: number;
}

const centavos = (v: number) => Math.round(v * 100) / 100;
/** Arredonda para cima ignorando erro de ponto flutuante (ex.: 64 / 16 = 4,0000000001). */
const teto = (v: number) => Math.ceil(v - 1e-9);

/** 10% das placas da parede, arredondado, com no mínimo 1 placa (13 → 1, 15 → 2, 4 → 1). */
export const sobraAcabamento = (placas: number) =>
  Math.max(1, Math.round(placas * SOBRA_ACABAMENTO_PERCENTUAL / 100 + 1e-9));

export function calcularOrcamento(e: EntradaOrcamento): ResultadoOrcamento | null {
  if (e.quantidadePlacas != null) {
    const qtd = Math.floor(e.quantidadePlacas);
    if (!(qtd > 0)) return null;
    return totais(qtd, qtd, 1, 0, qtd, 0, e);
  }
  if (!(e.larguraM > 0) || !(e.alturaM > 0)) return null;
  // Regra da loja: peças = largura (m) ÷ 0,16, sempre arredondando para cima.
  const pecas = teto(e.larguraM / LARGURA_PLACA_M);
  // Cada placa de 2,90 m rende quantas peças couberem na altura (60 cm → 4, 1,00 m → 2, 2,55 m → 1).
  const pecasPorPlaca = pecasNaPlaca(e.alturaM);
  const sobraPorPlacaCm = e.alturaM < ALTURA_PLACA_M ? Math.round((ALTURA_PLACA_M - pecasPorPlaca * e.alturaM) * 100) : 0;
  const placasInstalacao = teto(pecas / pecasPorPlaca);
  const placasExtras = sobraAcabamento(placasInstalacao);
  return totais(pecas, placasInstalacao, pecasPorPlaca, Math.max(0, sobraPorPlacaCm), placasInstalacao + placasExtras, placasExtras, e);
}

/** Peças inteiras da altura informada numa placa de 2,90 m (mínimo 1). */
export const pecasNaPlaca = (alturaM: number) => Math.max(1, Math.floor(ALTURA_PLACA_M / alturaM + 1e-9));

function totais(pecas: number, placasInstalacao: number, pecasPorPlaca: number, sobraPorPlacaCm: number, totalPlacas: number,
                placasExtras: number, e: EntradaOrcamento): ResultadoOrcamento {
  const totalPresilhas = e.comPresilhas === false ? 0 : totalPlacas * PRESILHAS_POR_PLACA;
  const valorPlacas = centavos(totalPlacas * e.precoPlaca);
  const valorPresilhas = centavos(totalPresilhas * e.precoPresilha);
  return {
    pecas, pecasPorPlaca, sobraPorPlacaCm, placasInstalacao, placasExtras, totalPlacas, totalPresilhas,
    valorPlacas, valorPresilhas, total: centavos(valorPlacas + valorPresilhas),
  };
}

const moeda = (v: number) => v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }).replace(/[  ]/g, ' ');
const numero = (v: number, casas = 2) => v.toLocaleString('pt-BR', { minimumFractionDigits: casas, maximumFractionDigits: casas });
const medidaCm = (m: number) => `${(Math.round(m * 1000) / 10).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} cm`;
/** Altura do pedaço: abaixo de 1 m em cm ("60 cm"), senão em metros ("2,00 m"). */
const medidaAltura = (m: number) => (m < 1 ? medidaCm(m) : `${numero(m)} m`);
const plural = (n: number, singular: string, pluralTexto: string) => `${n} ${n === 1 ? singular : pluralTexto}`;
const dataBr = (d: Date) =>
  `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}/${d.getFullYear()}`;

/** Último dia de validade: hoje + 5 dias. */
export function validadeAte(hoje: Date): Date {
  return new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() + DIAS_VALIDADE);
}

/** Texto no formato enviado ao cliente (WhatsApp). A sobra de acabamento entra no total sem ser detalhada. */
export function textoOrcamento(e: EntradaOrcamento, r: ResultadoOrcamento, hoje: Date = new Date()): string {
  const linhas: string[] = ['✨ ORÇAMENTO – RIPADOS WPC PREMIUM', ''];
  if (e.cliente.trim()) linhas.push(`👤 Cliente: ${e.cliente.trim()}`, '');
  if (e.quantidadePlacas == null)
    linhas.push('📐 Medidas da parede:', '', `* Largura: ${medidaCm(e.larguraM)}`, `* Altura: ${numero(e.alturaM)} m`, '');
  linhas.push('📦 Material:', '');
  if (e.cor?.trim()) linhas.push(`* Cor: ${e.cor.trim()}`);
  linhas.push(`* Total: ${plural(r.totalPlacas, 'placa', 'placas')}`);
  // Pela parede: quantos pedaços da altura saem de cada placa de 2,90 m e quanto sobra.
  if (e.quantidadePlacas == null && e.alturaM < ALTURA_PLACA_M) {
    linhas.push(`* ${plural(r.pecasPorPlaca, 'pedaço', 'pedaços')} de ${medidaAltura(e.alturaM)}`,
      r.sobraPorPlacaCm > 0 ? `* Sobra de ${r.sobraPorPlacaCm} cm` : '* Sem sobra');
  }
  linhas.push('');

  linhas.push('💰 Placas WPC:', '');
  if (e.precoPlaca < PRECO_ORIGINAL_PLACA) {
    // Total pelo preço cheio para o cliente ver o desconto (~texto~ = riscado no WhatsApp).
    const valorCheio = centavos(r.totalPlacas * PRECO_ORIGINAL_PLACA);
    linhas.push(`* Preço: ${r.totalPlacas} × ${moeda(PRECO_ORIGINAL_PLACA)} = ~${moeda(valorCheio)}~`,
      `* 🔥 Black Friday: ${moeda(r.valorPlacas)}`,
      `* Você economiza: ${moeda(centavos(valorCheio - r.valorPlacas))}`, '');
  } else {
    linhas.push(`* Preço: ${r.totalPlacas} × ${moeda(e.precoPlaca)} = ${moeda(r.valorPlacas)}`, '');
  }

  if (r.totalPresilhas > 0) linhas.push('🔧 Presilhas de fixação:', `* Total: ${moeda(r.valorPresilhas)}`, '');
  linhas.push('━━━━━━━━━━━━━━', '', `💵 TOTAL DO ORÇAMENTO: ${moeda(r.total)}`, '');
  linhas.push('💳 Formas de pagamento:', '', '* PIX', '* Parcelamos no cartão 💳 (Sujeito a taxa)', '');
  linhas.push(`⏳ Prazo de validade: ${DIAS_VALIDADE} dias (válido somente até ${dataBr(validadeAte(hoje))})`, '');
  linhas.push('Agradecemos pela preferência! 😊');
  return linhas.join('\n');
}
