/** Campos usados na busca local do PDV. */
export interface ProdutoBuscavel {
  sku: string;
  nome: string;
  codigoCor?: string | null;
}

/** Minúsculas e sem acento: "Freijó" → "freijo". */
export const normalizar = (t: string) => t.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();

/**
 * Filtro instantâneo sobre o catálogo carregado no PDV (sem ir à API).
 * Ordem: código exato, código começando, nome começando, contém em qualquer campo.
 */
export function filtrarProdutos<T extends ProdutoBuscavel>(produtos: readonly T[], texto: string, limite = 8): T[] {
  const t = normalizar(texto);
  if (!t) return [];
  const pontuados: { p: T; nota: number }[] = [];
  for (const p of produtos) {
    const sku = normalizar(p.sku);
    const nome = normalizar(p.nome);
    const cor = normalizar(p.codigoCor ?? '');
    let nota = 0;
    if (sku === t) nota = 4;
    else if (sku.startsWith(t)) nota = 3;
    else if (nome.startsWith(t) || nome.includes(' ' + t)) nota = 2;
    else if (nome.includes(t) || sku.includes(t) || cor.includes(t)) nota = 1;
    if (nota) pontuados.push({ p, nota });
  }
  return pontuados
    .sort((a, b) => b.nota - a.nota || a.p.nome.localeCompare(b.p.nome, 'pt-BR'))
    .slice(0, limite)
    .map(x => x.p);
}
