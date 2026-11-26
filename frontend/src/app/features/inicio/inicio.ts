import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';

/** Página inicial. O dashboard com indicadores substitui esta tela na etapa 8. */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, MatButtonModule, MatIconModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <h1>Olá, {{ primeiroNome() }}</h1>
      </div>
      <div class="cartao">
        <p class="texto-secundario">
          Você está conectado como <strong>{{ sessao.sessao()?.perfil }}</strong>
          @if (sessao.sessao()?.doisFatoresAtivo) { com verificação em duas etapas ativa. } @else { . }
        </p>
        @if (sessao.pode(gerenciarUsuarios)) {
          <a mat-stroked-button routerLink="/usuarios"><mat-icon>manage_accounts</mat-icon> Gerenciar usuários</a>
        }
      </div>
    </section>
  `,
  styles: `
    .cartao { background: var(--mat-sys-surface); border-radius: 16px; padding: 24px; }
    p { margin: 0 0 16px; }
  `,
})
export class Inicio {
  protected readonly sessao = inject(SessaoService);
  protected readonly gerenciarUsuarios = Permissao.UsuariosGerenciar;
  protected readonly primeiroNome = computed(() => this.sessao.sessao()?.nome?.split(' ')[0] ?? '');
}
