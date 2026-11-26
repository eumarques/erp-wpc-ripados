import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';

export type CondicaoPagamento = 'AVista' | 'APrazo';
export type StatusCompra = 'Recebida' | 'Cancelada';
export type StatusConta = 'Aberta' | 'Quitada' | 'Cancelada';

export interface CompraRequest {
  fornecedorId: string; condicao: CondicaoPagamento; parcelas: number; primeiroVencimento: string | null;
  data: string | null; numeroNotaFiscal: string | null; observacao: string | null;
  itens: { produtoId: string; quantidade: number; custoUnitario: number }[];
}

export interface CompraResumo {
  id: string; numero: number; data: string; fornecedorId: string; fornecedorNome: string; numeroNotaFiscal: string | null;
  condicao: CondicaoPagamento; total: number; quantidadeItens: number; status: StatusCompra;
}

export interface Parcela { id: string; parcela: number; totalParcelas: number; vencimento: string; valor: number; status: StatusConta; }

export interface CompraDetalhe extends Omit<CompraResumo, 'quantidadeItens'> {
  observacao: string | null; usuarioNome: string | null; canceladaEm: string | null; canceladaPorNome: string | null;
  motivoCancelamento: string | null;
  itens: { produtoId: string; sku: string; nome: string; quantidade: number; custoUnitario: number; total: number }[];
  parcelas: Parcela[];
}

export interface FiltroCompras {
  numero?: number | null; fornecedorId?: string | null; status?: StatusCompra | null; notaFiscal?: string;
  de?: string | null; ate?: string | null; pagina?: number; tamanho?: number;
}

@Injectable({ providedIn: 'root' })
export class ComprasService {
  private readonly http = inject(HttpClient);
  listar(f: FiltroCompras): Observable<Pagina<CompraResumo>> {
    return this.http.get<Pagina<CompraResumo>>('/api/compras', { params: parametros(f) });
  }
  obter(id: string): Observable<CompraDetalhe> { return this.http.get<CompraDetalhe>(`/api/compras/${id}`); }
  registrar(c: CompraRequest): Observable<CompraDetalhe> { return this.http.post<CompraDetalhe>('/api/compras', c); }
  cancelar(id: string, motivo: string): Observable<CompraDetalhe> {
    return this.http.post<CompraDetalhe>(`/api/compras/${id}/cancelar`, { motivo });
  }
}

/** Prévia das parcelas (mesma regra do backend: centavos restantes na 1ª parcela, vencimento mensal). */
export function previaParcelas(total: number, n: number, primeiro: Date | null): { numero: number; vencimento: Date | null; valor: number }[] {
  if (n < 1 || total <= 0) return [];
  const basica = Math.floor((total / n) * 100) / 100;
  const resto = Math.round((total - basica * n) * 100) / 100;
  return Array.from({ length: n }, (_, i) => {
    let venc: Date | null = null;
    if (primeiro) {
      venc = new Date(primeiro.getFullYear(), primeiro.getMonth() + i, 1);
      const ultimoDia = new Date(venc.getFullYear(), venc.getMonth() + 1, 0).getDate();
      venc.setDate(Math.min(primeiro.getDate(), ultimoDia));
    }
    return { numero: i + 1, vencimento: venc, valor: i === 0 ? Math.round((basica + resto) * 100) / 100 : basica };
  });
}
