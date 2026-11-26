import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Subject, catchError, debounceTime, firstValueFrom, of, switchMap } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { CadastrosService, FornecedorResumo } from '../cadastros/cadastros.service';
import { Produto, ProdutosService } from '../produtos/produtos.service';
import { CondicaoPagamento, ComprasService, previaParcelas } from './compras.service';

interface Linha { produto: Produto; quantidade: number; custoUnitario: number; }

const arredondar = (v: number) => Math.round((v + Number.EPSILON) * 100) / 100;

@Component({
  selector: 'app-nova-compra',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [
    CurrencyPipe, DatePipe, FormsModule, RouterLink, MatAutocompleteModule, MatButtonModule, MatButtonToggleModule,
    MatDatepickerModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, MatSelectModule,
  ],
  templateUrl: './nova-compra.html',
  styleUrl: './nova-compra.scss',
})
export class NovaCompra {
  private readonly compras = inject(ComprasService);
  private readonly cadastros = inject(CadastrosService);
  private readonly produtos = inject(ProdutosService);
  private readonly snack = inject(MatSnackBar);
  private readonly router = inject(Router);

  protected readonly fornecedor = signal<FornecedorResumo | null>(null);
  protected readonly sugestoesFornecedor = signal<FornecedorResumo[]>([]);
  protected readonly sugestoesProduto = signal<Produto[]>([]);
  protected readonly linhas = signal<Linha[]>([]);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected buscaFornecedor = '';
  protected buscaProduto = '';
  protected data: Date = new Date();
  protected readonly hoje = new Date();
  protected notaFiscal = '';
  protected observacao = '';
  protected readonly condicao = signal<CondicaoPagamento>('AVista');
  protected readonly parcelas = signal(1);
  protected readonly primeiroVencimento = signal<Date | null>(new Date(new Date().setDate(new Date().getDate() + 30)));
  protected readonly opcoesParcelas = Array.from({ length: 12 }, (_, i) => i + 1);

  private readonly buscaFornecedor$ = new Subject<string>();
  private readonly buscaProduto$ = new Subject<string>();

  protected readonly total = computed(() => arredondar(this.linhas().reduce((s, l) => s + arredondar(l.quantidade * l.custoUnitario), 0)));
  protected readonly previa = computed(() =>
    this.condicao() === 'APrazo' ? previaParcelas(this.total(), this.parcelas(), this.primeiroVencimento()) : []);
  protected readonly podeSalvar = computed(() =>
    !!this.fornecedor() && this.linhas().length > 0 && this.total() > 0 && !this.salvando()
    && this.linhas().every(l => l.quantidade >= 1 && l.custoUnitario >= 0)
    && (this.condicao() === 'AVista' || !!this.primeiroVencimento()));

  constructor() {
    this.buscaFornecedor$.pipe(debounceTime(250), switchMap(t => t.trim().length < 2 ? of(null)
      : this.cadastros.fornecedores({ busca: t.trim(), ativo: true, tamanho: 8 }).pipe(catchError(() => of(null)))),
      takeUntilDestroyed()).subscribe(r => this.sugestoesFornecedor.set(r?.itens ?? []));
    this.buscaProduto$.pipe(debounceTime(250), switchMap(t => t.trim().length < 2 ? of(null)
      : this.produtos.listar({ busca: t.trim(), ativo: true, tamanho: 8 }).pipe(catchError(() => of(null)))),
      takeUntilDestroyed()).subscribe(r => this.sugestoesProduto.set(r?.itens ?? []));
  }

  protected digitouFornecedor(t: string): void { this.buscaFornecedor$.next(t); }
  protected digitouProduto(t: string): void { this.buscaProduto$.next(t); }
  protected vazio(): string { return ''; }

  protected selecionarFornecedor(e: MatAutocompleteSelectedEvent): void {
    this.fornecedor.set(e.option.value);
    this.buscaFornecedor = '';
  }

  protected adicionarProduto(e: MatAutocompleteSelectedEvent): void {
    const p = e.option.value as Produto;
    if (!this.linhas().some(l => l.produto.id === p.id))
      this.linhas.set([...this.linhas(), { produto: p, quantidade: 1, custoUnitario: p.custoAquisicao ?? 0 }]);
    this.buscaProduto = '';
    this.sugestoesProduto.set([]);
  }

  protected alterar(linha: Linha, mudanca: Partial<Linha>): void {
    this.linhas.set(this.linhas().map(l => (l === linha ? { ...l, ...mudanca } : l)));
  }

  protected remover(linha: Linha): void { this.linhas.set(this.linhas().filter(l => l !== linha)); }

  protected async salvar(): Promise<void> {
    if (!this.podeSalvar()) return;
    this.salvando.set(true);
    this.erro.set(null);
    try {
      const c = await firstValueFrom(this.compras.registrar({
        fornecedorId: this.fornecedor()!.id, condicao: this.condicao(), parcelas: this.condicao() === 'APrazo' ? this.parcelas() : 1,
        primeiroVencimento: this.condicao() === 'APrazo' ? dataIso(this.primeiroVencimento()) : null,
        data: dataIso(this.data), numeroNotaFiscal: this.notaFiscal.trim() || null, observacao: this.observacao.trim() || null,
        itens: this.linhas().map(l => ({ produtoId: l.produto.id, quantidade: Math.floor(l.quantidade), custoUnitario: arredondar(l.custoUnitario) })),
      }));
      this.snack.open(`Compra nº ${c.numero} registrada. Estoque e custos atualizados.`, 'OK', { duration: 5000 });
      await this.router.navigate(['/compras']);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
