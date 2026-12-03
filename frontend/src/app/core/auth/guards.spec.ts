import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { autenticadoGuard, permissaoGuard, rotaPendencia } from './guards';
import { Sessao, SessaoService } from './sessao.service';

describe('guards de autenticação', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function executarGuard(sessao: Sessao): Promise<boolean | UrlTree> {
    const resultado = TestBed.runInInjectionContext(() => autenticadoGuard({} as never, {} as never)) as Promise<boolean | UrlTree>;
    http.expectOne('/api/auth/eu').flush(sessao);
    return resultado;
  }

  const url = (r: boolean | UrlTree) => (r instanceof UrlTree ? TestBed.inject(Router).serializeUrl(r) : r);

  it('redireciona para o login quando não autenticado', async () => {
    expect(url(await executarGuard({ autenticado: false }))).toBe('/login');
  });

  it('obriga a trocar a senha temporária antes do 2FA', async () => {
    const r = await executarGuard({ autenticado: true, exigeTrocarSenha: true, exigeConfigurar2fa: true });
    expect(url(r)).toBe('/conta/trocar-senha');
  });

  it('obriga administrador a configurar 2FA', async () => {
    expect(url(await executarGuard({ autenticado: true, exigeConfigurar2fa: true }))).toBe('/conta/configurar-2fa');
  });

  it('libera quando não há pendências', async () => {
    expect(await executarGuard({ autenticado: true, permissoes: [] })).toBe(true);
  });

  it('bloqueia rota sem a permissão necessária', async () => {
    const sessao = TestBed.inject(SessaoService);
    const carregar = sessao.carregar();
    http.expectOne('/api/auth/eu').flush({ autenticado: true, permissoes: ['Vendas.Realizar'] });
    await carregar;

    const negado = await TestBed.runInInjectionContext(() => permissaoGuard('Usuarios.Gerenciar')({} as never, {} as never));
    const liberado = await TestBed.runInInjectionContext(() => permissaoGuard('Vendas.Realizar')({} as never, {} as never));
    expect(url(negado as UrlTree)).toBe('/');
    expect(liberado).toBe(true);
  });

  it('em janela nova (sessão ainda vazia), espera carregar antes de checar a permissão', async () => {
    const r = TestBed.runInInjectionContext(() => permissaoGuard('Vendas.Realizar')({} as never, {} as never)) as Promise<boolean | UrlTree>;
    http.expectOne('/api/auth/eu').flush({ autenticado: true, permissoes: ['Vendas.Realizar'] });
    expect(await r).toBe(true);
  });

  it('rotaPendencia não exige nada para sessão regular', () => {
    expect(rotaPendencia({ autenticado: true })).toBeNull();
  });
});
