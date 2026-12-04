import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';
import { Endereco } from '../../shared/endereco-campos';

export type TipoPessoa = 'Fisica' | 'Juridica';

export interface ClienteResumo {
  id: string; nome: string; tipoPessoa: TipoPessoa; documentoMascarado: string | null; telefone: string | null;
  email: string | null; cidade: string | null; uf: string | null; ativo: boolean;
}

export interface Cliente {
  id: string; nome: string; tipoPessoa: TipoPessoa; documento: string | null; email: string | null; telefone: string | null;
  endereco: Endereco; observacoes: string | null; consentimentoLgpdEm: string | null; ativo: boolean; criadoEm: string;
  inscricaoEstadual: string | null;
}

export interface SalvarCliente {
  nome: string; tipoPessoa: TipoPessoa; documento: string | null; email: string | null; telefone: string | null;
  endereco: Partial<Endereco>; observacoes: string | null; consentimentoLgpd: boolean; ativo: boolean;
  inscricaoEstadual: string | null;
}

export interface FornecedorResumo {
  id: string; razaoSocial: string; nomeFantasia: string | null; documento: string | null; telefone: string | null;
  email: string | null; cidade: string | null; uf: string | null; ativo: boolean;
}

export interface Fornecedor {
  id: string; razaoSocial: string; nomeFantasia: string | null; documento: string | null; email: string | null;
  telefone: string | null; endereco: Endereco; observacoes: string | null; ativo: boolean;
}

export type SalvarFornecedor = Omit<Fornecedor, 'id' | 'endereco'> & { endereco: Partial<Endereco> };

export interface FiltroCadastro { busca?: string; ativo?: boolean | null; pagina?: number; tamanho?: number; }

@Injectable({ providedIn: 'root' })
export class CadastrosService {
  private readonly http = inject(HttpClient);

  clientes(f: FiltroCadastro): Observable<Pagina<ClienteResumo>> {
    return this.http.get<Pagina<ClienteResumo>>('/api/clientes', { params: parametros(f) });
  }
  cliente(id: string): Observable<Cliente> { return this.http.get<Cliente>(`/api/clientes/${id}`); }
  criarCliente(c: SalvarCliente): Observable<Cliente> { return this.http.post<Cliente>('/api/clientes', c); }
  atualizarCliente(id: string, c: SalvarCliente): Observable<Cliente> { return this.http.put<Cliente>(`/api/clientes/${id}`, c); }
  exportarCliente(id: string): Observable<Blob> { return this.http.get(`/api/clientes/${id}/exportar`, { responseType: 'blob' }); }
  anonimizarCliente(id: string): Observable<void> { return this.http.post<void>(`/api/clientes/${id}/anonimizar`, {}); }

  fornecedores(f: FiltroCadastro): Observable<Pagina<FornecedorResumo>> {
    return this.http.get<Pagina<FornecedorResumo>>('/api/fornecedores', { params: parametros(f) });
  }
  fornecedor(id: string): Observable<Fornecedor> { return this.http.get<Fornecedor>(`/api/fornecedores/${id}`); }
  criarFornecedor(f: SalvarFornecedor): Observable<Fornecedor> { return this.http.post<Fornecedor>('/api/fornecedores', f); }
  atualizarFornecedor(id: string, f: SalvarFornecedor): Observable<Fornecedor> {
    return this.http.put<Fornecedor>(`/api/fornecedores/${id}`, f);
  }
}

/** Converte os campos do formulário de endereço (strings vazias → null, CEP só dígitos). */
export function enderecoParaApi(e: Partial<Endereco>): Partial<Endereco> {
  const v = (s: string | null | undefined) => (s && s.trim() ? s.trim() : null);
  return {
    cep: v(e.cep)?.replace(/\D/g, '') ?? null, logradouro: v(e.logradouro), numero: v(e.numero), complemento: v(e.complemento),
    bairro: v(e.bairro), cidade: v(e.cidade), uf: e.uf ?? null,
  };
}
