import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface Usuario {
  id: string;
  nomeCompleto: string;
  usuario: string;
  email: string | null;
  perfil: 'Administrador' | 'Vendedor';
  ativo: boolean;
  doisFatoresAtivo: boolean;
  bloqueadoAte: string | null;
  ultimoAcessoEm: string | null;
  permissoes: string[];
  comissaoPercentual: number;
}

export interface CriarUsuario {
  nomeCompleto: string; usuario: string; email: string | null; perfil: string;
  senhaTemporaria: string; permissoes: string[]; comissaoPercentual: number;
}

export interface AtualizarUsuario {
  nomeCompleto: string; email: string | null; perfil: string; ativo: boolean; permissoes: string[]; comissaoPercentual: number;
}

@Injectable({ providedIn: 'root' })
export class UsuariosService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/usuarios';

  listar(): Observable<Usuario[]> { return this.http.get<Usuario[]>(this.url); }
  catalogoPermissoes(): Observable<string[]> { return this.http.get<string[]>(`${this.url}/permissoes`); }
  criar(dados: CriarUsuario): Observable<Usuario> { return this.http.post<Usuario>(this.url, dados); }
  atualizar(id: string, dados: AtualizarUsuario): Observable<Usuario> { return this.http.put<Usuario>(`${this.url}/${id}`, dados); }
  redefinirSenha(id: string, senhaTemporaria: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${id}/redefinir-senha`, { senhaTemporaria });
  }
  redefinir2fa(id: string): Observable<void> { return this.http.post<void>(`${this.url}/${id}/redefinir-2fa`, {}); }
  desbloquear(id: string): Observable<void> { return this.http.post<void>(`${this.url}/${id}/desbloquear`, {}); }
}
