import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { parametros } from '../../core/http/pagina';

export interface Indicadores { faturamento: number; vendas: number; ticketMedio: number; lucroBruto: number; margemBruta: number; }
export interface PontoDiario { dia: string; faturamento: number; lucroBruto: number; vendas: number; }
export interface ItemRanking { rotulo: string; detalhe: string | null; valor: number; quantidade: number; lucro: number | null; }

export interface ComissaoVendedor { vendedorId: string; vendedor: string; vendas: number; totalVendido: number; comissao: number; }

export interface Dashboard {
  de: string; ate: string; atual: Indicadores; anterior: Indicadores; serie: PontoDiario[];
  formasPagamento: ItemRanking[]; topProdutos: ItemRanking[]; vendedores: ItemRanking[];
  valorEstoque: number; produtosAbaixoMinimo: number; pagarProximos7Dias: number; receberProximos7Dias: number; contasVencidas: number;
}

@Injectable({ providedIn: 'root' })
export class RelatoriosService {
  private readonly http = inject(HttpClient);

  dashboard(de: string, ate: string): Observable<Dashboard> {
    return this.http.get<Dashboard>('/api/relatorios/dashboard', { params: parametros({ de, ate }) });
  }

  comissoes(de: string, ate: string): Observable<ComissaoVendedor[]> {
    return this.http.get<ComissaoVendedor[]>('/api/relatorios/comissoes', { params: parametros({ de, ate }) });
  }

  /** Baixa um CSV (autenticado pelo cookie) e dispara o download no navegador. */
  baixar(arquivo: 'vendas' | 'produtos-vendidos' | 'estoque' | 'comissoes', de?: string, ate?: string): Observable<Blob> {
    return this.http.get(`/api/relatorios/${arquivo}.csv`, { params: parametros({ de, ate }), responseType: 'blob' });
  }
}

/** Variação percentual com tratamento de base zero. */
export function variacao(atual: number, anterior: number): number | null {
  if (anterior === 0) return atual === 0 ? 0 : null;
  return Math.round(((atual - anterior) / Math.abs(anterior)) * 1000) / 10;
}
