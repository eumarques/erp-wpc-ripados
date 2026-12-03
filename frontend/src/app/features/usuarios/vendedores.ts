import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { ComissaoVendedor, RelatoriosService } from '../relatorios/relatorios.service';
import { SenhaTemporariaDialogo } from './senha-temporaria-dialogo';
import { UsuarioDialogo, UsuarioDialogoDados } from './usuario-dialogo';
import { Usuario, UsuariosService } from './usuarios.service';

interface LinhaVendedor extends Usuario { vendas: number; totalVendido: number; comissao: number; }

@Component({
  selector: 'app-vendedores',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [
    CurrencyPipe, DecimalPipe, FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule,
    MatMenuModule, MatProgressBarModule, MatTableModule,
  ],
  templateUrl: './vendedores.html',
  styleUrl: './vendedores.scss',
})
export class Vendedores implements OnInit {
  private readonly usuarios = inject(UsuariosService);
  private readonly relatorios = inject(RelatoriosService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly podeVerVendas = inject(SessaoService).pode(Permissao.RelatoriosVisualizar);

  protected readonly colunas = ['nome', 'login', 'comissaoPercentual', 'vendas', 'totalVendido', 'comissao', 'situacao', 'acoes']
    .filter(c => this.podeVerVendas || !['vendas', 'totalVendido', 'comissao'].includes(c));
  protected readonly carregando = signal(true);
  private readonly lista = signal<Usuario[]>([]);
  private readonly desempenho = signal<ComissaoVendedor[]>([]);
  private catalogo: string[] = [];

  protected de: Date | null = new Date(new Date().getFullYear(), new Date().getMonth(), 1);
  protected ate: Date | null = new Date();

  protected readonly vendedores = computed<LinhaVendedor[]>(() => {
    const porId = new Map(this.desempenho().map(d => [d.vendedorId, d]));
    return this.lista()
      .filter(u => u.perfil === 'Vendedor')
      .map(u => {
        const d = porId.get(u.id);
        return { ...u, vendas: d?.vendas ?? 0, totalVendido: d?.totalVendido ?? 0, comissao: d?.comissao ?? 0 };
      })
      .sort((a, b) => Number(b.ativo) - Number(a.ativo) || b.totalVendido - a.totalVendido || a.nomeCompleto.localeCompare(b.nomeCompleto));
  });
  protected readonly totais = computed(() => this.vendedores().reduce(
    (t, v) => ({ vendas: t.vendas + v.vendas, totalVendido: t.totalVendido + v.totalVendido, comissao: t.comissao + v.comissao }),
    { vendas: 0, totalVendido: 0, comissao: 0 }));

  async ngOnInit(): Promise<void> {
    try {
      this.catalogo = await firstValueFrom(this.usuarios.catalogoPermissoes());
    } catch { /* o diálogo funciona sem o catálogo; erros de carga aparecem abaixo */ }
    await this.carregar();
  }

  protected async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      const [lista, desempenho] = await Promise.all([
        firstValueFrom(this.usuarios.listar()),
        this.podeVerVendas && this.de && this.ate
          ? firstValueFrom(this.relatorios.comissoes(dataIso(this.de)!, dataIso(this.ate)!))
          : Promise.resolve([] as ComissaoVendedor[]),
      ]);
      this.lista.set(lista);
      this.desempenho.set(desempenho);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }

  protected novo(): void { this.abrir(null); }
  protected editar(v: Usuario): void { this.abrir(v); }

  protected redefinirSenha(v: Usuario): void {
    this.dialogo.open(SenhaTemporariaDialogo, { data: v, width: '440px', maxWidth: '95vw' });
  }

  private abrir(usuario: Usuario | null): void {
    const data: UsuarioDialogoDados = { usuario, catalogo: this.catalogo, tipo: 'vendedor' };
    this.dialogo.open(UsuarioDialogo, { data, width: '720px', maxWidth: '95vw', autoFocus: 'first-tabbable' })
      .afterClosed().subscribe(salvo => { if (salvo) this.carregar(); });
  }
}
