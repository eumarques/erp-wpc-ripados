import { Component, OnInit, effect, inject, signal, viewChild } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginator, MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatSort, MatSortModule } from '@angular/material/sort';
import { MatTableDataSource, MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Observable, firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { SessaoService } from '../../core/auth/sessao.service';
import { Usuario, UsuariosService } from './usuarios.service';
import { UsuarioDialogo, UsuarioDialogoDados } from './usuario-dialogo';
import { SenhaTemporariaDialogo } from './senha-temporaria-dialogo';
import { ConfirmarDialogo, ConfirmarDialogoDados } from '../../shared/confirmar-dialogo';

@Component({
  selector: 'app-usuarios-lista',
  imports: [
    DatePipe, DecimalPipe, MatButtonModule, MatChipsModule, MatFormFieldModule, MatIconModule, MatInputModule, MatMenuModule,
    MatPaginatorModule, MatProgressBarModule, MatSortModule, MatTableModule, MatTooltipModule,
  ],
  templateUrl: './usuarios-lista.html',
  styleUrl: './usuarios-lista.scss',
})
export class UsuariosLista implements OnInit {
  private readonly servico = inject(UsuariosService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly sessao = inject(SessaoService);

  protected readonly colunas = ['nomeCompleto', 'usuario', 'perfil', 'comissao', 'situacao', 'doisFatoresAtivo', 'ultimoAcessoEm', 'acoes'];
  protected readonly dados = new MatTableDataSource<Usuario>([]);
  protected readonly carregando = signal(true);
  private catalogo: string[] = [];

  private readonly paginador = viewChild.required(MatPaginator);
  private readonly ordenacao = viewChild.required(MatSort);

  constructor() {
    effect(() => {
      this.dados.paginator = this.paginador();
      this.dados.sort = this.ordenacao();
    });
    this.dados.filterPredicate = (u, filtro) =>
      [u.nomeCompleto, u.usuario, u.email ?? '', u.perfil].join(' ').toLowerCase().includes(filtro);
  }

  async ngOnInit(): Promise<void> {
    try {
      this.catalogo = await firstValueFrom(this.servico.catalogoPermissoes());
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
    await this.carregar();
  }

  protected filtrar(texto: string): void {
    this.dados.filter = texto.trim().toLowerCase();
    this.dados.paginator?.firstPage();
  }

  protected bloqueado(u: Usuario): boolean {
    return !!u.bloqueadoAte && new Date(u.bloqueadoAte) > new Date();
  }

  protected novo(): void { this.abrirDialogo(null); }
  protected editar(u: Usuario): void { this.abrirDialogo(u); }

  protected redefinirSenha(u: Usuario): void {
    this.dialogo.open(SenhaTemporariaDialogo, { data: u, width: '440px', maxWidth: '95vw' })
      .afterClosed().subscribe(ok => { if (ok) this.carregar(); });
  }

  protected redefinir2fa(u: Usuario): void {
    this.confirmar({
      titulo: 'Redefinir verificação em duas etapas',
      mensagem: `${u.nomeCompleto} precisará configurar o aplicativo autenticador novamente no próximo acesso.`,
      confirmar: 'Redefinir',
    }, () => this.servico.redefinir2fa(u.id), 'Verificação em duas etapas redefinida.');
  }

  protected desbloquear(u: Usuario): void {
    this.confirmar({
      titulo: 'Desbloquear usuário',
      mensagem: `Liberar o acesso de ${u.nomeCompleto}, bloqueado por tentativas de login inválidas?`,
      confirmar: 'Desbloquear',
    }, () => this.servico.desbloquear(u.id), 'Usuário desbloqueado.');
  }

  private abrirDialogo(usuario: Usuario | null): void {
    const data: UsuarioDialogoDados = { usuario, catalogo: this.catalogo };
    this.dialogo.open(UsuarioDialogo, { data, width: '720px', maxWidth: '95vw', autoFocus: 'first-tabbable' })
      .afterClosed().subscribe(salvo => { if (salvo) this.carregar(); });
  }

  private confirmar(dados: ConfirmarDialogoDados, acao: () => Observable<void>, sucesso: string): void {
    this.dialogo.open(ConfirmarDialogo, { data: dados, maxWidth: '95vw' }).afterClosed().subscribe(async ok => {
      if (!ok) return;
      try {
        await firstValueFrom(acao());
        this.snack.open(sucesso, 'OK', { duration: 4000 });
        await this.carregar();
      } catch (e) {
        this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
      }
    });
  }

  private async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      this.dados.data = await firstValueFrom(this.servico.listar());
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
