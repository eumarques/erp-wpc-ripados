import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';

export interface Categoria { id: string; nome: string; ativo: boolean; quantidadeProdutos: number; }

export interface Produto {
  id: string; sku: string; nome: string; codigoCor: string | null; unidadesPorCaixa: number | null; categoriaId: string; categoriaNome: string;
  custoAquisicao: number | null; precoVenda: number; margemPercentual: number | null;
  quantidadeEstoque: number; estoqueMinimo: number; abaixoDoMinimo: boolean; ativo: boolean;
  /** Versão da foto (nula = sem foto). */
  fotoVersao?: string | null;
}

/** URL da foto com a versão (o navegador guarda em cache até a foto mudar). */
export function urlFoto(p: Pick<Produto, 'id' | 'fotoVersao'>): string | null {
  return p.fotoVersao ? `/api/produtos/${p.id}/foto?v=${p.fotoVersao}` : null;
}

export interface SalvarProduto {
  sku: string; nome?: string | null; codigoCor: string | null; unidadesPorCaixa: number | null; categoriaId: string; custoAquisicao: number; precoVenda: number;
  estoqueMinimo: number; estoqueInicial?: number;
}

export type OrdenacaoProdutos = 'Nome' | 'Sku' | 'Categoria' | 'Preco' | 'Estoque';

export interface FiltroProdutos {
  busca?: string; categoriaId?: string | null; ativo?: boolean | null; somenteAbaixoMinimo?: boolean;
  ordenar?: OrdenacaoProdutos; decrescente?: boolean; pagina?: number; tamanho?: number;
}

export type TipoMovimentacao = 'Entrada' | 'Saida';
export type OrigemMovimentacao = 'Venda' | 'CancelamentoVenda' | 'Compra' | 'CancelamentoCompra' | 'AjusteManual';

export const ROTULO_ORIGEM: Record<OrigemMovimentacao, string> = {
  Venda: 'Venda', CancelamentoVenda: 'Cancelamento de venda', Compra: 'Compra',
  CancelamentoCompra: 'Cancelamento de compra', AjusteManual: 'Ajuste manual',
};

export interface Movimentacao {
  id: string; data: string; produtoId: string; sku: string; produtoNome: string; tipo: TipoMovimentacao;
  origem: OrigemMovimentacao; origemId: string | null; quantidade: number; saldoAnterior: number;
  saldoPosterior: number; justificativa: string | null; usuarioId: string; usuarioNome: string | null;
}

export interface FiltroMovimentacoes {
  produtoId?: string | null; busca?: string; tipo?: TipoMovimentacao | null; origem?: OrigemMovimentacao | null;
  de?: string | null; ate?: string | null; pagina?: number; tamanho?: number;
}

@Injectable({ providedIn: 'root' })
export class ProdutosService {
  private readonly http = inject(HttpClient);

  listar(f: FiltroProdutos): Observable<Pagina<Produto>> {
    return this.http.get<Pagina<Produto>>('/api/produtos', { params: parametros(f) });
  }
  obter(id: string): Observable<Produto> { return this.http.get<Produto>(`/api/produtos/${id}`); }
  criar(p: SalvarProduto): Observable<Produto> { return this.http.post<Produto>('/api/produtos', p); }
  atualizar(id: string, p: SalvarProduto): Observable<Produto> { return this.http.put<Produto>(`/api/produtos/${id}`, p); }
  salvarFoto(id: string, foto: Blob): Observable<Produto> {
    return this.http.put<Produto>(`/api/produtos/${id}/foto`, foto, { headers: { 'Content-Type': foto.type || 'image/jpeg' } });
  }
  removerFoto(id: string): Observable<void> { return this.http.delete<void>(`/api/produtos/${id}/foto`); }
  alterarSituacao(id: string, ativo: boolean): Observable<void> {
    return this.http.post<void>(`/api/produtos/${id}/situacao`, { ativo });
  }

  categorias(): Observable<Categoria[]> { return this.http.get<Categoria[]>('/api/categorias'); }
  criarCategoria(nome: string): Observable<Categoria> { return this.http.post<Categoria>('/api/categorias', { nome, ativo: true }); }
  atualizarCategoria(id: string, nome: string, ativo: boolean): Observable<Categoria> {
    return this.http.put<Categoria>(`/api/categorias/${id}`, { nome, ativo });
  }

  movimentacoes(f: FiltroMovimentacoes): Observable<Pagina<Movimentacao>> {
    return this.http.get<Pagina<Movimentacao>>('/api/estoque/movimentacoes', { params: parametros(f) });
  }
  ajustar(produtoId: string, tipo: TipoMovimentacao, quantidade: number, justificativa: string): Observable<Movimentacao> {
    return this.http.post<Movimentacao>('/api/estoque/ajustes', { produtoId, tipo, quantidade, justificativa });
  }
}

/** "560 un · 35 cx" — divide o saldo em caixas fechadas e unidades avulsas quando o produto vem em caixa. */
export function descreverEmCaixas(unidades: number, porCaixa: number | null): string | null {
  if (!porCaixa || porCaixa <= 1 || unidades <= 0) return null;
  const caixas = Math.floor(unidades / porCaixa);
  const avulsas = unidades % porCaixa;
  const partes = [];
  if (caixas) partes.push(`${caixas} cx`);
  if (avulsas) partes.push(`${avulsas} un avulsa${avulsas > 1 ? 's' : ''}`);
  return partes.join(' + ');
}
