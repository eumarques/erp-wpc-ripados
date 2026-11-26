import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';
import { FormaPagamento } from '../vendas/vendas.service';

export type TipoConta = 'pagar' | 'receber';
export type StatusConta = 'Aberta' | 'Quitada' | 'Cancelada';
export type TipoCategoria = 'Receita' | 'Despesa' | 'Transferencia';
export type TipoLancamento = 'Entrada' | 'Saida';

export interface ResumoCaixa {
  id: string; abertoEm: string; abertoPorNome: string | null; valorAbertura: number; vendasDinheiro: number;
  outrasEntradasDinheiro: number; suprimentos: number; sangrias: number; saidasDinheiro: number; saldoEsperado: number;
  status: 'Aberto' | 'Fechado'; fechadoEm: string | null; fechadoPorNome: string | null; valorInformado: number | null;
  diferenca: number | null; observacao: string | null;
}

export interface Conta {
  id: string; tipo: 'Pagar' | 'Receber'; descricao: string; pessoaId: string | null; pessoaNome: string | null;
  categoriaFinanceiraId: string; categoriaNome: string; valor: number; vencimento: string; parcela: number; totalParcelas: number;
  status: StatusConta; quitadaEm: string | null; valorPago: number | null; compraId: string | null; vencida: boolean;
}

export interface TotaisContas { emAberto: number; vencido: number; venceHoje: number; aVencer7Dias: number; }

export interface Categoria { id: string; nome: string; tipo: TipoCategoria; ativo: boolean; sistema: boolean; }

export interface Lancamento {
  id: string; data: string; tipo: TipoLancamento; origem: string; descricao: string; categoriaNome: string; valor: number;
  formaPagamento: FormaPagamento | null; usuarioNome: string | null;
}

export interface Resultado {
  de: string; ate: string; quantidadeVendas: number; receitaBruta: number; descontos: number; receitaLiquida: number; cmv: number;
  lucroBruto: number; margemBruta: number; taxasCartao: number; despesasOperacionais: number;
  despesas: { descricao: string; valor: number }[]; outrasReceitas: number; receitas: { descricao: string; valor: number }[];
  lucroLiquido: number; margemLiquida: number; entradasCaixa: number; saidasCaixa: number;
}

export const ROTULO_ORIGEM_LANCAMENTO: Record<string, string> = {
  Venda: 'Venda', CancelamentoVenda: 'Cancelamento de venda', TaxaCartao: 'Taxa de cartão', ContaPagar: 'Conta a pagar',
  ContaReceber: 'Conta a receber', Manual: 'Lançamento avulso', Suprimento: 'Suprimento', Sangria: 'Sangria',
};

@Injectable({ providedIn: 'root' })
export class FinanceiroService {
  private readonly http = inject(HttpClient);

  // Caixa
  caixaAtual(): Observable<ResumoCaixa | null> {
    return this.http.get<ResumoCaixa>('/api/caixa/atual', { observe: 'response' }).pipe(map(r => (r.status === 204 ? null : r.body)));
  }
  historicoCaixa(pagina = 1, tamanho = 10): Observable<Pagina<ResumoCaixa>> {
    return this.http.get<Pagina<ResumoCaixa>>('/api/caixa/historico', { params: parametros({ pagina, tamanho }) });
  }
  abrirCaixa(valorAbertura: number, observacao: string | null) { return this.http.post<ResumoCaixa>('/api/caixa/abrir', { valorAbertura, observacao }); }
  movimentarCaixa(tipo: 'suprimento' | 'sangria', valor: number, descricao: string) {
    return this.http.post<ResumoCaixa>(`/api/caixa/${tipo}`, { valor, descricao });
  }
  fecharCaixa(valorContado: number, observacao: string | null) { return this.http.post<ResumoCaixa>('/api/caixa/fechar', { valorContado, observacao }); }

  // Contas
  contas(tipo: TipoConta, f: object): Observable<{ pagina: Pagina<Conta>; totais: TotaisContas }> {
    return this.http.get<{ pagina: Pagina<Conta>; totais: TotaisContas }>(`/api/financeiro/contas-${tipo}`, { params: parametros(f) });
  }
  criarConta(tipo: TipoConta, c: { descricao: string; categoriaFinanceiraId: string; valor: number; vencimento: string; parcelas: number }) {
    return this.http.post<Conta[]>(`/api/financeiro/contas-${tipo}`, c);
  }
  quitar(tipo: TipoConta, id: string, valorPago: number, forma: FormaPagamento, data: string | null) {
    return this.http.post<Conta>(`/api/financeiro/contas-${tipo}/${id}/quitar`, { valorPago, forma, data });
  }
  estornar(tipo: TipoConta, id: string, motivo: string) { return this.http.post<Conta>(`/api/financeiro/contas-${tipo}/${id}/estornar`, { motivo }); }
  cancelarConta(tipo: TipoConta, id: string, motivo: string) { return this.http.post<Conta>(`/api/financeiro/contas-${tipo}/${id}/cancelar`, { motivo }); }

  // Fluxo, categorias e resultado
  lancamentos(f: object): Observable<{ pagina: Pagina<Lancamento>; entradas: number; saidas: number; saldo: number }> {
    return this.http.get<{ pagina: Pagina<Lancamento>; entradas: number; saidas: number; saldo: number }>('/api/financeiro/lancamentos', { params: parametros(f) });
  }
  novoLancamento(l: { tipo: TipoLancamento; categoriaFinanceiraId: string; valor: number; descricao: string; forma: FormaPagamento; data: string | null }) {
    return this.http.post<Lancamento>('/api/financeiro/lancamentos', l);
  }
  categorias(): Observable<Categoria[]> { return this.http.get<Categoria[]>('/api/financeiro/categorias'); }
  criarCategoria(nome: string, tipo: TipoCategoria) { return this.http.post<Categoria>('/api/financeiro/categorias', { nome, tipo }); }
  resultado(de: string, ate: string): Observable<Resultado> {
    return this.http.get<Resultado>('/api/financeiro/resultado', { params: parametros({ de, ate }) });
  }
}
