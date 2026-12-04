import { Component, ElementRef, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Subject, catchError, debounceTime, firstValueFrom, of, switchMap, tap } from 'rxjs';
import { SessaoService } from '../../../core/auth/sessao.service';
import { Permissao } from '../../../core/auth/permissoes';
import { mensagemErro } from '../../../core/http/erros';
import { Produto, ProdutosService, descreverEmCaixas, urlFoto } from '../../produtos/produtos.service';
import {
  FormaPagamento, ICONE_FORMA, ParametrosVenda, ROTULO_FORMA, Simulacao, VendaRequest, VendasService,
} from '../vendas.service';
import { VendaConcluidaDialogo } from './venda-concluida-dialogo';
import { CadastrosService, ClienteResumo } from '../../cadastros/cadastros.service';
import { ClienteDialogo } from '../../cadastros/cliente-dialogo';
import { CODIGO_PRESILHA, PRESILHAS_POR_PLACA } from '../../orcamento/calculo-orcamento';
import { filtrarProdutos } from './filtro-produtos';

/** Máximo da API por página: até isso, o catálogo inteiro fica em memória no PDV. */
const TAMANHO_CATALOGO = 100;
import { FinanceiroService } from '../../financeiro/financeiro.service';
import { RouterLink } from '@angular/router';

interface LinhaCarrinho { produto: Produto; quantidade: number; }
interface LinhaPagamento { id: number; forma: FormaPagamento; valor: number; parcelas: number; automatico: boolean; }

/** Arredondamento monetário igual ao do backend. */
const arredondar = (v: number) => Math.round((v + Number.EPSILON) * 100) / 100;

@Component({
  selector: 'app-pdv',
  imports: [
    CurrencyPipe, DecimalPipe, FormsModule, RouterLink, MatAutocompleteModule, MatButtonModule, MatButtonToggleModule,
    MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MatProgressSpinnerModule, MatSelectModule,
    MatTooltipModule, MatSlideToggleModule,
  ],
  templateUrl: './pdv.html',
  styleUrl: './pdv.scss',
  host: { '(document:keydown)': 'atalho($event)' },
})
export class Pdv implements OnInit {
  protected readonly emCaixas = descreverEmCaixas;
  private readonly produtosServico = inject(ProdutosService);
  private readonly vendas = inject(VendasService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  private readonly sessao = inject(SessaoService);
  private readonly cadastros = inject(CadastrosService);
  private readonly financeiro = inject(FinanceiroService);

  protected readonly rotuloForma = ROTULO_FORMA;
  protected readonly iconeForma = ICONE_FORMA;
  protected readonly formas: FormaPagamento[] = ['Pix', 'Dinheiro', 'Debito', 'Credito'];
  protected readonly podeEstoqueNegativo = this.sessao.pode(Permissao.EstoquePermitirNegativo);

  private readonly campoBusca = viewChild.required<ElementRef<HTMLInputElement>>('campoBusca');

  protected readonly parametros = signal<ParametrosVenda | null>(null);
  protected readonly carrinho = signal<LinhaCarrinho[]>([]);
  protected readonly pagamentos = signal<LinhaPagamento[]>([]);
  /** Regra da loja: uma forma de pagamento por venda; desconto manual só no PIX. */
  protected readonly formaEscolhida = computed(() => this.pagamentos()[0]?.forma ?? null);
  protected readonly descontoLiberado = computed(() => this.formaEscolhida() === 'Pix');
  /** Desconto PIX (configuração, ex.: 5%) é opcional: o operador liga quando quiser conceder. Começa desligado. */
  protected readonly descontoPixAtivo = signal(false);
  protected readonly simulacao = signal<Simulacao | null>(null);
  protected readonly simulando = signal(false);
  protected readonly finalizando = signal(false);
  protected readonly sugestoes = signal<Produto[]>([]);
  protected readonly urlFoto = urlFoto;

  // ---------- Cliente (obrigatório: o servidor recusa venda sem cliente) ----------
  protected readonly podeConsultarClientes = this.sessao.pode(Permissao.ClientesVisualizar);
  protected readonly podeCadastrarCliente = this.sessao.pode(Permissao.ClientesGerenciar);
  protected readonly cliente = signal<{ id: string; nome: string; documento: string | null } | null>(null);
  protected readonly sugestoesClientes = signal<ClienteResumo[]>([]);
  protected buscaCliente = '';
  private readonly buscaCliente$ = new Subject<string>();

  protected busca = '';
  protected descontoValor = 0;
  protected descontoModo: 'valor' | 'percentual' = 'valor';
  protected observacao = '';
  protected justificativaNegativo = '';

  private proximoId = 1;
  private readonly busca$ = new Subject<string>();
  private readonly mudancas$ = new Subject<void>();

  protected readonly subtotalLocal = computed(() =>
    arredondar(this.carrinho().reduce((s, l) => s + arredondar(l.produto.precoVenda * l.quantidade), 0)));

  protected readonly parcelasCredito = computed(() => {
    const p = this.parametros();
    if (!p) return [];
    return Array.from({ length: p.maximoParcelasCredito }, (_, i) => i + 1)
      .map(n => ({ n, taxa: p.taxas.find(t => t.forma === 'Credito' && t.parcelas === n)?.percentual ?? null }));
  });

  /** Opções do crédito com total e valor de cada parcela (mesma conta do backend: acréscimo sobre o valor dos produtos). */
  protected readonly opcoesParcelas = computed(() => {
    const s = this.simulacao();
    const base = s ? s.subtotal - s.descontoManual : this.subtotalLocal();
    return this.parcelasCredito().map(o => {
      if (o.taxa === null) return { ...o, total: null, parcela: null };
      const total = arredondar(base + arredondar(base * o.taxa / 100));
      return { ...o, total, parcela: total / o.n };
    });
  });

  protected opcaoParcela(n: number) {
    return this.opcoesParcelas().find(o => o.n === n);
  }

  protected readonly podeFinalizar = computed(() => {
    const s = this.simulacao();
    return !!s && this.carrinho().length > 0 && s.pendencias.length === 0 && !this.simulando() && !this.finalizando()
      && (!this.precisaJustificativa() || this.justificativaNegativo.trim().length >= 5);
  });

  protected readonly precisaJustificativa = computed(() =>
    this.podeEstoqueNegativo && this.carrinho().some(l => l.quantidade > l.produto.quantidadeEstoque));

  constructor() {
    this.busca$.pipe(
      debounceTime(150),
      switchMap(texto => texto.trim().length < 2 ? of(null)
        : this.produtosServico.listar({ busca: texto.trim(), ativo: true, tamanho: 8 }).pipe(catchError(e => {
            this.snack.open(`Erro ao buscar produtos: ${mensagemErro(e)}`, 'OK', { duration: 8000 });
            return of(null);
          }))),
      takeUntilDestroyed(),
    ).subscribe(r => this.sugestoes.set(r?.itens ?? []));

    this.buscaCliente$.pipe(
      debounceTime(250),
      switchMap(t => t.trim().length < 2 ? of(null)
        : this.cadastros.clientes({ busca: t.trim(), ativo: true, tamanho: 6 }).pipe(catchError(() => of(null)))),
      takeUntilDestroyed(),
    ).subscribe(r => this.sugestoesClientes.set(r?.itens ?? []));

    this.mudancas$.pipe(
      tap(() => this.simulando.set(true)),
      debounceTime(250),
      switchMap(() => this.carrinho().length === 0 ? of(null)
        : this.vendas.simular(this.montarRequisicao()).pipe(catchError(e => {
            this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
            return of(null);
          }))),
      takeUntilDestroyed(),
    ).subscribe(s => {
      this.simulacao.set(s);
      this.simulando.set(false);
      if (s) this.sincronizarPagamentoAutomatico(s);
    });
  }

  async ngOnInit(): Promise<void> {
    void this.carregarCatalogo();
    try {
      this.parametros.set(await firstValueFrom(this.vendas.parametros()));
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
    if (this.sessao.pode(Permissao.CaixaOperar)) {
      try { this.caixaAberto.set(!!(await firstValueFrom(this.financeiro.caixaAtual()))); } catch { /* aviso opcional */ }
    } else {
      this.caixaAberto.set(null);
    }
    this.focarBusca();
  }

  /** Dinheiro exige caixa aberto (backend valida; aqui só orienta o operador). */
  protected readonly caixaAberto = signal<boolean | null>(null);

  protected atalho(e: KeyboardEvent): void {
    if (e.key === 'F2') { e.preventDefault(); this.focarBusca(); }
    if (e.key === 'F9' && this.podeFinalizar()) { e.preventDefault(); this.finalizar(); }
  }

  // ---------- Produtos ----------

  /**
   * Ao escolher uma sugestão, o autocomplete grava o próprio Produto no ngModel (não um texto).
   * Só textos seguem para a busca; antes, o objeto quebrava o fluxo e as buscas seguintes paravam.
   */
  protected aoDigitar(texto: unknown): void {
    if (typeof texto !== 'string') return;
    const catalogo = this.catalogo();
    // Catálogo em memória: resultado na hora, a cada tecla, sem esperar a API.
    if (catalogo) this.sugestoes.set(filtrarProdutos(catalogo, texto));
    else this.busca$.next(texto);
  }

  /**
   * Produtos ativos ficam em memória para a busca ser instantânea (a loja tem poucos itens).
   * Recarregado ao abrir o PDV e após cada venda (estoque exibido nas sugestões). Acima de uma página, volta a buscar na API.
   */
  private readonly catalogo = signal<Produto[] | null>(null);
  private async carregarCatalogo(): Promise<void> {
    try {
      const r = await firstValueFrom(this.produtosServico.listar({ ativo: true, tamanho: TAMANHO_CATALOGO, ordenar: 'Nome' }));
      this.catalogo.set(r.total <= r.itens.length ? r.itens : null);
    } catch {
      this.catalogo.set(null); // segue buscando pela API
    }
  }

  /** Enter: adiciona pelo SKU exato (leitor de código de barras) ou a única sugestão. */
  protected async aoConfirmarBusca(): Promise<void> {
    const texto = typeof this.busca === 'string' ? this.busca.trim() : '';
    if (!texto) return;
    let itens: Produto[];
    const catalogo = this.catalogo();
    if (catalogo) {
      itens = filtrarProdutos(catalogo, texto);
    } else {
      try {
        itens = (await firstValueFrom(this.produtosServico.listar({ busca: texto, ativo: true, tamanho: 8 }))).itens;
      } catch (e) {
        this.snack.open(`Erro ao buscar produtos: ${mensagemErro(e)}`, 'OK', { duration: 8000 });
        return;
      }
    }
    if (itens.length === 0) this.snack.open(`Nenhum produto encontrado para "${texto}".`, 'OK', { duration: 4000 });
    const exato = itens.find(p => p.sku.toUpperCase() === texto.toUpperCase()) ?? (itens.length === 1 ? itens[0] : null);
    if (exato) this.adicionar(exato);
    else this.sugestoes.set(itens);
  }

  protected aoSelecionar(e: MatAutocompleteSelectedEvent): void {
    this.adicionar(e.option.value as Produto);
  }

  protected exibirProduto(): string { return ''; }

  private adicionar(p: Produto): void {
    const linhas = this.carrinho();
    const existente = linhas.find(l => l.produto.id === p.id);
    // Presilha nova já entra com 4 por placa do carrinho (ou 4, se ainda não houver placas).
    const inicial = this.ehPresilha(p) ? Math.max(1, this.placasNoCarrinho()) * PRESILHAS_POR_PLACA : 1;
    this.carrinho.set(existente
      ? linhas.map(l => (l === existente ? { ...l, quantidade: l.quantidade + 1 } : l))
      : [...linhas, { produto: p, quantidade: inicial }]);
    this.busca = '';
    this.sugestoes.set([]);
    this.alterou();
    this.focarBusca();
  }

  /** Soma uma caixa fechada (peças por caixa do produto) à linha. */
  protected adicionarCaixa(linha: LinhaCarrinho): void {
    if (linha.produto.unidadesPorCaixa) this.alterarQuantidade(linha, linha.quantidade + linha.produto.unidadesPorCaixa);
  }

  protected readonly presilhasPorPeca = PRESILHAS_POR_PLACA;
  protected ehPresilha(p: Produto): boolean { return p.sku.toUpperCase() === CODIGO_PRESILHA; }
  /** Total de placas (tudo que não é presilha) no carrinho. */
  protected placasNoCarrinho(): number {
    return this.carrinho().filter(l => !this.ehPresilha(l.produto)).reduce((s, l) => s + l.quantidade, 0);
  }
  /** Peças que a quantidade atual de presilhas atende (4 por peça). */
  protected pecasDaPresilha(linha: LinhaCarrinho): number { return Math.floor(linha.quantidade / PRESILHAS_POR_PLACA); }
  /** Informa o número de peças: quantidade de presilhas = peças × 4. */
  protected presilhasParaPecas(linha: LinhaCarrinho, pecas: number): void {
    const n = Math.floor(Number(pecas));
    if (n > 0) this.alterarQuantidade(linha, n * PRESILHAS_POR_PLACA);
  }

  protected alterarQuantidade(linha: LinhaCarrinho, quantidade: number): void {
    const q = Math.max(1, Math.floor(Number(quantidade) || 1));
    this.carrinho.set(this.carrinho().map(l => (l === linha ? { ...l, quantidade: q } : l)));
    this.alterou();
  }

  protected remover(linha: LinhaCarrinho): void {
    this.carrinho.set(this.carrinho().filter(l => l !== linha));
    if (this.carrinho().length === 0) this.pagamentos.set([]);
    this.alterou();
  }

  protected itemSimulado(produtoId: string) {
    return this.simulacao()?.itens.find(i => i.produtoId === produtoId);
  }

  protected digitouCliente(t: unknown): void {
    if (typeof t === 'string') this.buscaCliente$.next(t);
  }

  protected selecionarCliente(e: MatAutocompleteSelectedEvent): void {
    const c = e.option.value as ClienteResumo;
    this.definirCliente({ id: c.id, nome: c.nome, documento: c.documentoMascarado });
    this.buscaCliente = '';
    this.sugestoesClientes.set([]);
  }

  protected novoCliente(): void {
    this.dialogo.open(ClienteDialogo, { data: null, width: '720px', maxWidth: '95vw' }).afterClosed().subscribe(c => {
      if (c) this.definirCliente({ id: c.id, nome: c.nome, documento: c.documento });
    });
  }

  protected definirCliente(c: { id: string; nome: string; documento: string | null } | null): void {
    this.cliente.set(c);
    this.alterou(); // a pendência "Selecione o cliente" vem da simulação
  }

  // ---------- Desconto ----------

  protected descontoEmReais(): number {
    if (!this.descontoLiberado()) return 0;
    const v = Math.max(0, Number(this.descontoValor) || 0);
    return this.descontoModo === 'percentual' ? arredondar(this.subtotalLocal() * v / 100) : arredondar(v);
  }

  // ---------- Pagamentos ----------

  /** Escolhe a forma de pagamento (substitui a anterior: a venda aceita uma só). */
  protected adicionarPagamento(forma: FormaPagamento): void {
    const s = this.simulacao();
    if (forma !== 'Pix') this.descontoValor = 0; // desconto manual só vale no PIX
    // Valor sugerido: no PIX, já com o desconto PIX se estiver ligado; a simulação acerta o valor final.
    const valor = s ? (forma === 'Pix' && this.descontoPixAtivo() ? s.totalSePix : s.subtotal - s.descontoManual) : 0;
    this.pagamentos.set([{ id: this.proximoId++, forma, valor: arredondar(Math.max(0, valor)), parcelas: 1, automatico: true }]);
    this.alterou();
  }

  protected alterarPagamento(p: LinhaPagamento, mudanca: Partial<LinhaPagamento>): void {
    this.pagamentos.set(this.pagamentos().map(x => (x.id === p.id ? { ...x, ...mudanca } : x)));
    this.alterou();
  }

  protected removerPagamento(p: LinhaPagamento): void {
    this.pagamentos.set(this.pagamentos().filter(x => x.id !== p.id));
    this.alterou();
  }

  protected taxaDe(p: LinhaPagamento): number | null {
    return this.simulacao()?.pagamentos.find(x => x.forma === p.forma && x.parcelas === p.parcelas)?.taxaPercentual ?? null;
  }

  /**
   * Um único pagamento adicionado pelos botões acompanha o total quando o carrinho muda.
   * Se o operador digitar o valor, deixa de ser automático.
   */
  private sincronizarPagamentoAutomatico(s: Simulacao): void {
    const lista = this.pagamentos();
    if (lista.length !== 1 || !lista[0].automatico || lista[0].forma === 'Dinheiro') return;
    // O total da simulação já reflete a escolha do desconto PIX (ligado ou não).
    const alvo = s.total;
    if (arredondar(lista[0].valor) !== arredondar(alvo)) {
      this.pagamentos.set([{ ...lista[0], valor: arredondar(alvo) }]);
      this.alterou();
    }
  }

  // ---------- Finalização ----------

  protected alterou(): void { this.mudancas$.next(); }

  protected alternarDescontoPix(ativo: boolean): void {
    this.descontoPixAtivo.set(ativo);
    // Pagamento automático acompanha o novo total quando a simulação voltar.
    this.alterou();
  }

  protected async finalizar(): Promise<void> {
    if (!this.podeFinalizar()) return;
    this.finalizando.set(true);
    try {
      const venda = await firstValueFrom(this.vendas.registrar(this.montarRequisicao()));
      const troco = this.simulacao()?.troco ?? 0;
      this.limpar();
      void this.carregarCatalogo(); // estoque mudou com a venda
      this.dialogo.open(VendaConcluidaDialogo, { data: { venda, troco }, width: '420px', maxWidth: '95vw' })
        .afterClosed().subscribe(() => this.focarBusca());
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 8000 });
      this.alterou(); // atualiza estoque/preços exibidos
    } finally {
      this.finalizando.set(false);
    }
  }

  protected limpar(): void {
    this.carrinho.set([]);
    this.pagamentos.set([]);
    this.simulacao.set(null);
    this.descontoValor = 0;
    this.descontoPixAtivo.set(false);
    this.observacao = '';
    this.justificativaNegativo = '';
    this.cliente.set(null);
    this.buscaCliente = '';
    this.focarBusca();
  }

  private montarRequisicao(): VendaRequest {
    return {
      itens: this.carrinho().map(l => ({ produtoId: l.produto.id, quantidade: l.quantidade })),
      desconto: this.descontoEmReais(),
      pagamentos: this.pagamentos().map(p => ({
        forma: p.forma, valor: arredondar(Number(p.valor) || 0), parcelas: p.forma === 'Credito' ? p.parcelas : 1,
      })).filter(p => p.valor > 0),
      clienteId: this.cliente()?.id ?? null,
      observacao: this.observacao.trim() || null,
      justificativaEstoqueNegativo: this.justificativaNegativo.trim() || null,
      aplicarDescontoPix: this.descontoPixAtivo(),
    };
  }

  private focarBusca(): void {
    setTimeout(() => this.campoBusca().nativeElement.focus());
  }
}
