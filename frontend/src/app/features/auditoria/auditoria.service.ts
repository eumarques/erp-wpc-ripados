import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Pagina, parametros } from '../../core/http/pagina';

export interface LogAuditoria {
  id: number; data: string; usuarioNome: string | null; acao: string; entidade: string; entidadeId: string | null;
  valoresAnteriores: string | null; valoresNovos: string | null; ip: string | null;
}

export interface FiltroAuditoria {
  de?: string | null; ate?: string | null; acao?: string | null; usuario?: string | null; entidade?: string | null;
  pagina: number; tamanho: number;
}

@Injectable({ providedIn: 'root' })
export class AuditoriaService {
  private readonly http = inject(HttpClient);

  listar(f: FiltroAuditoria): Observable<Pagina<LogAuditoria>> {
    return this.http.get<Pagina<LogAuditoria>>('/api/auditoria', { params: parametros(f) });
  }
  entidades(): Observable<string[]> { return this.http.get<string[]>('/api/auditoria/entidades'); }
}

/** Formata o JSON gravado na auditoria para leitura; devolve o texto original se não for JSON válido. */
export function formatarJson(valor: string | null): string {
  if (!valor) return '—';
  try { return JSON.stringify(JSON.parse(valor), null, 2); } catch { return valor; }
}
