import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { SessaoService } from '../../core/auth/sessao.service';
import { MENU } from '../../layout/shell/shell';

/** Página inicial com atalhos para os módulos liberados. O dashboard com indicadores chega na etapa 8. */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, MatIconModule],
  template: `
    <section class="pagina">
      <div class="pagina-cabecalho">
        <div>
          <h1>{{ saudacao() }}, {{ primeiroNome() }}</h1>
          <span class="subtitulo">
            {{ sessao.sessao()?.perfil }}
            @if (sessao.sessao()?.doisFatoresAtivo) { · verificação em duas etapas ativa }
          </span>
        </div>
      </div>

      @for (secao of secoes(); track secao.titulo) {
        <h2 class="secao">{{ secao.titulo }}</h2>
        <div class="atalhos">
          @for (item of secao.itens; track item.rota) {
            <a class="atalho" [routerLink]="item.rota">
              <span class="icone"><mat-icon aria-hidden="true">{{ item.icone }}</mat-icon></span>
              <span class="texto">
                <strong>{{ item.rotulo }}</strong>
                <span>{{ item.descricao }}</span>
              </span>
              <mat-icon class="seta" aria-hidden="true">chevron_right</mat-icon>
            </a>
          }
        </div>
      } @empty {
        <p class="texto-secundario">Seu usuário ainda não tem módulos liberados. Fale com o administrador.</p>
      }
    </section>
  `,
  styles: `
    .secao { font: var(--mat-sys-title-small); color: var(--mat-sys-on-surface-variant); margin: 24px 0 10px; }
    .atalhos { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 12px; }
    .atalho {
      display: flex; align-items: center; gap: 14px; padding: 16px; min-height: 72px; box-sizing: border-box;
      border-radius: 14px; border: 1px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface);
      color: inherit; text-decoration: none; cursor: pointer;
      transition: border-color 150ms ease, background-color 150ms ease;
      &:hover { border-color: var(--mat-sys-primary); background: var(--mat-sys-surface-container); }
      &:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    }
    .icone {
      display: grid; place-items: center; width: 44px; height: 44px; flex-shrink: 0; border-radius: 12px;
      background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container);
    }
    .texto { display: flex; flex-direction: column; min-width: 0; flex: 1;
      strong { font: var(--mat-sys-title-small); }
      span { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); } }
    .seta { color: var(--mat-sys-on-surface-variant); }
  `,
})
export class Inicio {
  protected readonly sessao = inject(SessaoService);
  protected readonly primeiroNome = computed(() => this.sessao.sessao()?.nome?.split(' ')[0] ?? '');
  protected readonly saudacao = computed(() => {
    const h = new Date().getHours();
    return h < 12 ? 'Bom dia' : h < 18 ? 'Boa tarde' : 'Boa noite';
  });
  protected readonly secoes = computed(() => {
    this.sessao.sessao();
    return MENU.map(s => ({ ...s, itens: s.itens.filter(i => !i.permissao || this.sessao.pode(i.permissao)) }))
      .filter(s => s.itens.length > 0);
  });
}
