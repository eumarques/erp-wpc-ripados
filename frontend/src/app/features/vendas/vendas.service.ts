import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';

export type FormaPagamento = 'Pix' | 'Dinheiro' | 'Debito' | 'Credito';
export type StatusVenda = 'Concluida' | 'Cancelada';

export const ROTULO_FORMA: Record<FormaPagamento, string> = {
  Pix: 'PIX', Dinheiro: 'Dinheiro', Debito: 'Débito', Credito: 'Crédito',
};

export const ICONE_FORMA: Record<FormaPagamento, string> = {
  Pix: 'qr_code_2', Dinheiro: 'payments', Debito: 'credit_card', Credito: 'credit_score',
};

export interface TaxaCartao { forma: FormaPagamento; parcelas: number; percentual: number; }

export interface ParametrosVenda {
  descontoPixPercentual: number; descontoMaximoVendedorPercentual: number; maximoParcelasCredito: number;
  taxas: TaxaCartao[]; nomeEmpresa: string; documentoEmpresa: string;
}

export interface ItemVendaRequest { produtoId: string; quantidade: number; }
export interface PagamentoRequest { forma: FormaPagamento; valor: number; parcelas: number; }

export interface VendaRequest {
  itens: ItemVendaRequest[]; desconto: number; pagamentos: PagamentoRequest[];
  clienteId?: string | null; observacao?: string | null; justificativaEstoqueNegativo?: string | null;
  /** Concede o desconto PIX (venda toda no PIX). */
  aplicarDescontoPix?: boolean;
}

export interface Pagamento {
  forma: FormaPagamento; valor: number; parcelas: number; taxaPercentual: number; valorTaxa: number;
  valorLiquido: number; troco: number;
}

export interface ItemSimulado {
  produtoId: string; sku: string; nome: string; quantidade: number; precoUnitario: number;
  desconto: number; total: number; estoqueDisponivel: number;
}

export interface Simulacao {
  subtotal: number; descontoManual: number; descontoPix: number; total: number; totalSePix: number;
  totalRecebido: number; restante: number; troco: number; totalTaxas: number;
  itens: ItemSimulado[]; pagamentos: Pagamento[]; pendencias: string[]; avisos: string[];
  /** Acréscimo do crédito (taxa da maquininha repassada ao cliente). */
  acrescimo: number;
}

export interface VendaResumo {
  id: string; numero: number; data: string; clienteNome: string | null; vendedorId: string; vendedorNome: string | null;
  status: StatusVenda; total: number; quantidadeItens: number; formas: FormaPagamento[];
}

export interface VendaDetalhe {
  id: string; numero: number; data: string; clienteId: string | null; clienteNome: string | null; clienteDocumento: string | null;
  vendedorId: string; vendedorNome: string | null; status: StatusVenda; subtotal: number; desconto: number; descontoPix: number;
  total: number; acrescimo: number; totalTaxas: number; observacao: string | null; canceladaEm: string | null; canceladaPorNome: string | null;
  motivoCancelamento: string | null;
  itens: { produtoId: string; sku: string; nome: string; quantidade: number; precoUnitario: number; desconto: number; total: number }[];
  pagamentos: Pagamento[];
}

export interface FiltroVendas {
  numero?: number | null; status?: StatusVenda | null; forma?: FormaPagamento | null; clienteId?: string | null;
  de?: string | null; ate?: string | null; pagina?: number; tamanho?: number;
}

@Injectable({ providedIn: 'root' })
export class VendasService {
  private readonly http = inject(HttpClient);

  parametros(): Observable<ParametrosVenda> { return this.http.get<ParametrosVenda>('/api/vendas/parametros'); }
  simular(req: VendaRequest): Observable<Simulacao> { return this.http.post<Simulacao>('/api/vendas/simular', req); }
  registrar(req: VendaRequest): Observable<VendaDetalhe> { return this.http.post<VendaDetalhe>('/api/vendas', req); }
  obter(id: string): Observable<VendaDetalhe> { return this.http.get<VendaDetalhe>(`/api/vendas/${id}`); }
  listar(f: FiltroVendas): Observable<Pagina<VendaResumo>> {
    return this.http.get<Pagina<VendaResumo>>('/api/vendas', { params: parametros(f) });
  }
  cancelar(id: string, motivo: string): Observable<VendaDetalhe> {
    return this.http.post<VendaDetalhe>(`/api/vendas/${id}/cancelar`, { motivo });
  }
  /** Corrige venda antiga registrada sem cliente (só preenche, não troca). */
  vincularCliente(id: string, clienteId: string): Observable<VendaDetalhe> {
    return this.http.post<VendaDetalhe>(`/api/vendas/${id}/cliente`, { clienteId });
  }
}
