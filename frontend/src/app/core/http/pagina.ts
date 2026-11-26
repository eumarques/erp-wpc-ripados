import { HttpParams } from '@angular/common/http';

export interface Pagina<T> { itens: T[]; total: number; numeroPagina: number; tamanho: number; }

/** Monta query string ignorando valores vazios. */
export function parametros(filtro: object): HttpParams {
  let p = new HttpParams();
  for (const [chave, valor] of Object.entries(filtro)) {
    if (valor === null || valor === undefined || valor === '') continue;
    p = p.set(chave, String(valor));
  }
  return p;
}

/** Data local (yyyy-MM-dd) sem conversão de fuso, para filtros DateOnly do backend. */
export function dataIso(d: Date | null | undefined): string | null {
  if (!d) return null;
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mm}-${dd}`;
}
