import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { Sessao, SessaoService } from './sessao.service';

/** Destino obrigatório quando há pendência de segurança (ou null se não houver). */
export function rotaPendencia(s: Sessao): string | null {
  if (s.exigeTrocarSenha) return '/conta/trocar-senha';
  if (s.exigeConfigurar2fa) return '/conta/configurar-2fa';
  return null;
}

async function obterSessao(): Promise<Sessao | null> {
  try {
    return await inject(SessaoService).garantirCarregada();
  } catch {
    return null;
  }
}

/** Área interna: exige login e nenhuma pendência de senha/2FA. */
export const autenticadoGuard: CanActivateFn = async (): Promise<boolean | UrlTree> => {
  const router = inject(Router);
  const s = await obterSessao();
  if (!s?.autenticado) return router.parseUrl('/login');
  const pendencia = rotaPendencia(s);
  return pendencia ? router.parseUrl(pendencia) : true;
};

/** Telas de troca de senha e 2FA: exigem apenas login. */
export const pendenciaGuard: CanActivateFn = async (): Promise<boolean | UrlTree> => {
  const router = inject(Router);
  const s = await obterSessao();
  return s?.autenticado ? true : router.parseUrl('/login');
};

export function permissaoGuard(permissao: string): CanActivateFn {
  // Espera a sessão carregar: numa janela nova (ex.: comprovante) os guards rodam em paralelo e a sessão ainda está vazia.
  return async (): Promise<boolean | UrlTree> => {
    const router = inject(Router);
    const sessao = inject(SessaoService);
    await obterSessao();
    return sessao.pode(permissao) ? true : router.parseUrl('/');
  };
}
