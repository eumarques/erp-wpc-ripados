import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { TelefonePipe } from '../../core/formatacao';
import { mensagemErro } from '../../core/http/erros';
import { ConfirmarDialogo } from '../../shared/confirmar-dialogo';
import { CadastrosService, ClienteResumo } from './cadastros.service';
import { ClienteDialogo } from './cliente-dialogo';
import { PedirDadosCliente } from '../../shared/pedir-dados-cliente';

@Component({
  selector: 'app-clientes-lista',
  imports: [
    FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatMenuModule, MatPaginatorModule,
    MatProgressBarModule, MatSelectModule, MatTableModule, TelefonePipe, PedirDadosCliente,
  ],
  templateUrl: './clientes-lista.html',
  styles: `table { min-width: 820px; } .acoes { text-align: right; width: 56px; } .nome { font-weight: 500; }
    .linha-inativa td { color: var(--mat-sys-on-surface-variant); }`,
})
export class ClientesLista implements OnInit {
  private readonly servico = inject(CadastrosService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly sessao = inject(SessaoService);

  protected readonly podeGerenciar = this.sessao.pode(Permissao.ClientesGerenciar);
  protected readonly podeAnonimizar = this.sessao.pode(Permissao.ClientesAnonimizar);
  protected readonly podeVendas = this.sessao.pode(Permissao.VendasVisualizar);
  protected readonly colunas = ['nome', 'documento', 'telefone', 'email', 'cidade', 'situacao', 'acoes'];
  protected readonly itens = signal<ClienteResumo[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);

  protected busca = '';
  protected ativo: boolean | null = true;
  protected pagina = 1;
  protected tamanho = 25;
  private readonly busca$ = new Subject<void>();

  constructor() {
    this.busca$.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => this.recarregar(true));
  }

  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected buscar(): void { this.busca$.next(); }
  protected filtrar(): void { this.recarregar(true); }
  protected paginar(e: PageEvent): void { this.pagina = e.pageIndex + 1; this.tamanho = e.pageSize; this.recarregar(); }

  protected abrir(id: string | null): void {
    this.dialogo.open(ClienteDialogo, { data: id, width: '720px', maxWidth: '95vw' })
      .afterClosed().subscribe(c => { if (c) this.recarregar(); });
  }

  protected compras(c: ClienteResumo): void {
    this.router.navigate(['/vendas'], { queryParams: { clienteId: c.id, cliente: c.nome } });
  }

  protected async exportar(c: ClienteResumo): Promise<void> {
    try {
      const blob = await firstValueFrom(this.servico.exportarCliente(c.id));
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `dados-${c.nome.toLowerCase().replace(/\s+/g, '-')}.json`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
  }

  protected anonimizar(c: ClienteResumo): void {
    this.dialogo.open(ConfirmarDialogo, {
      data: {
        titulo: 'Anonimizar dados do cliente (LGPD)',
        mensagem: `Os dados pessoais de ${c.nome} (nome, documento, contato e endereço) serão apagados definitivamente. ` +
          'As vendas continuam registradas, sem identificação. Esta ação não pode ser desfeita.',
        confirmar: 'Anonimizar',
      },
      maxWidth: '95vw',
    }).afterClosed().subscribe(async ok => {
      if (!ok) return;
      try {
        await firstValueFrom(this.servico.anonimizarCliente(c.id));
        this.snack.open('Dados pessoais removidos.', 'OK', { duration: 4000 });
        await this.recarregar();
      } catch (e) {
        this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
      }
    });
  }

  private async recarregar(primeira = false): Promise<void> {
    if (primeira) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.clientes({ busca: this.busca, ativo: this.ativo, pagina: this.pagina, tamanho: this.tamanho }));
      this.itens.set(r.itens);
      this.total.set(r.total);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
