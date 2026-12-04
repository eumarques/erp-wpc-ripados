import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { Categoria, FiltroProdutos, OrdenacaoProdutos, Produto, ProdutosService, descreverEmCaixas, urlFoto } from './produtos.service';
import { ProdutoDialogo } from './produto-dialogo';
import { CategoriasDialogo } from './categorias-dialogo';
import { AjusteEstoqueDialogo } from './ajuste-estoque-dialogo';

const ORDENACAO: Record<string, OrdenacaoProdutos> = {
  nome: 'Nome', sku: 'Sku', categoria: 'Categoria', preco: 'Preco', estoque: 'Estoque',
};

@Component({
  selector: 'app-produtos-lista',
  imports: [
    CurrencyPipe, DecimalPipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatMenuModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatSortModule,
    MatTableModule, MatTooltipModule,
  ],
  templateUrl: './produtos-lista.html',
  styleUrl: './produtos-lista.scss',
})
export class ProdutosLista implements OnInit {
  protected readonly emCaixas = descreverEmCaixas;
  private readonly servico = inject(ProdutosService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly router = inject(Router);
  protected readonly sessao = inject(SessaoService);

  protected readonly podeGerenciar = this.sessao.pode(Permissao.ProdutosGerenciar);
  protected readonly podeAjustar = this.sessao.pode(Permissao.EstoqueAjustar);
  protected readonly podeVerEstoque = this.sessao.pode(Permissao.EstoqueVisualizar);
  protected readonly urlFoto = urlFoto;
  protected readonly colunas = [
    'sku', 'nome', 'categoria', 'preco', 'estoque', 'acoes',
  ];

  protected readonly produtos = signal<Produto[]>([]);
  protected readonly total = signal(0);
  protected readonly categorias = signal<Categoria[]>([]);
  protected readonly carregando = signal(true);

  protected filtro: Required<Pick<FiltroProdutos, 'busca' | 'somenteAbaixoMinimo' | 'pagina' | 'tamanho' | 'ordenar' | 'decrescente'>>
    & { categoriaId: string | null; ativo: boolean | null } = {
    busca: '', categoriaId: null, ativo: true, somenteAbaixoMinimo: false,
    ordenar: 'Nome', decrescente: false, pagina: 1, tamanho: 25,
  };

  private readonly busca$ = new Subject<void>();

  constructor() {
    this.busca$.pipe(debounceTime(200), takeUntilDestroyed()).subscribe(() => this.recarregar(true));
  }

  async ngOnInit(): Promise<void> {
    await Promise.all([this.carregarCategorias(), this.recarregar()]);
  }

  protected buscar(): void { this.busca$.next(); }

  protected filtrar(): void { this.recarregar(true); }

  protected paginar(e: PageEvent): void {
    this.filtro.pagina = e.pageIndex + 1;
    this.filtro.tamanho = e.pageSize;
    this.recarregar();
  }

  protected ordenar(s: Sort): void {
    this.filtro.ordenar = s.direction ? ORDENACAO[s.active] : 'Nome';
    this.filtro.decrescente = s.direction === 'desc';
    this.recarregar(true);
  }

  protected novo(): void { this.abrirProduto(null); }
  protected editar(p: Produto): void { this.abrirProduto(p); }

  protected gerenciarCategorias(): void {
    this.dialogo.open(CategoriasDialogo, { width: '560px', maxWidth: '95vw' })
      .afterClosed().subscribe(() => this.carregarCategorias());
  }

  protected ajustar(p: Produto): void {
    this.dialogo.open(AjusteEstoqueDialogo, { data: p, width: '480px', maxWidth: '95vw' })
      .afterClosed().subscribe(ok => { if (ok) this.recarregar(); });
  }

  protected historico(p: Produto): void {
    this.router.navigate(['/estoque'], { queryParams: { produtoId: p.id, produto: `${p.sku} — ${p.nome}` } });
  }

  protected async alternarSituacao(p: Produto): Promise<void> {
    try {
      await firstValueFrom(this.servico.alterarSituacao(p.id, !p.ativo));
      this.snack.open(p.ativo ? 'Produto desativado.' : 'Produto reativado.', 'OK', { duration: 4000 });
      await this.recarregar();
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
  }

  private abrirProduto(produto: Produto | null): void {
    this.dialogo.open(ProdutoDialogo, {
      data: { produto, categorias: this.categorias().filter(c => c.ativo || c.id === produto?.categoriaId), podeAjustar: this.podeAjustar },
      width: '640px', maxWidth: '95vw',
    }).afterClosed().subscribe(ok => { if (ok) this.recarregar(); });
  }

  private async carregarCategorias(): Promise<void> {
    try {
      this.categorias.set(await firstValueFrom(this.servico.categorias()));
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
  }

  private async recarregar(voltarPrimeiraPagina = false): Promise<void> {
    if (voltarPrimeiraPagina) this.filtro.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.listar(this.filtro));
      this.produtos.set(r.itens);
      this.total.set(r.total);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
