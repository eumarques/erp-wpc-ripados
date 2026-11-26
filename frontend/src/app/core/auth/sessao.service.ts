import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface Sessao {
  autenticado: boolean;
  id?: string;
  nome?: string;
  usuario?: string;
  perfil?: 'Administrador' | 'Vendedor';
  permissoes?: string[];
  doisFatoresAtivo?: boolean;
  exigeTrocarSenha?: boolean;
  exigeConfigurar2fa?: boolean;
}

export type ResultadoLogin = 'ok' | 'requer2fa';

@Injectable({ providedIn: 'root' })
export class SessaoService {
  private readonly http = inject(HttpClient);
  private readonly _sessao = signal<Sessao | null>(null);

  readonly sessao = this._sessao.asReadonly();
  readonly autenticado = computed(() => this._sessao()?.autenticado === true);
  readonly temPendencia = computed(() => {
    const s = this._sessao();
    return !!s?.exigeTrocarSenha || !!s?.exigeConfigurar2fa;
  });

  pode(permissao: string): boolean {
    return this._sessao()?.permissoes?.includes(permissao) ?? false;
  }

  /** Também renova o token XSRF (emitido em todo GET da API). */
  async carregar(): Promise<Sessao> {
    const s = await firstValueFrom(this.http.get<Sessao>('/api/auth/eu'));
    this._sessao.set(s);
    return s;
  }

  /** Garante que o cookie XSRF exista antes do primeiro POST. */
  async garantirCarregada(): Promise<Sessao> {
    return this._sessao() ?? this.carregar();
  }

  async login(usuario: string, senha: string): Promise<ResultadoLogin> {
    await this.garantirCarregada();
    const r = await firstValueFrom(this.http.post<{ status: ResultadoLogin }>('/api/auth/login', { usuario, senha }));
    await this.carregar();
    return r.status;
  }

  async login2fa(codigo: string): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/login/2fa', { codigo }));
    await this.carregar();
  }

  async loginRecuperacao(codigo: string): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/login/recuperacao', { codigo }));
    await this.carregar();
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/logout', {}));
    } finally {
      this._sessao.set(null);
    }
  }

  limpar(): void {
    this._sessao.set(null);
  }
}
