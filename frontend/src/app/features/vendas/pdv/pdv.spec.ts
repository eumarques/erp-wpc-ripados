import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Pdv } from './pdv';
import { Produto } from '../../produtos/produtos.service';
import { Simulacao } from '../vendas.service';

const produto: Produto = {
  id: 'p1', sku: 'WPC-01', nome: 'Ripado WPC', codigoCor: null, unidadesPorCaixa: null, categoriaId: 'c', categoriaNome: 'Placas', custoAquisicao: null,
  precoVenda: 100, margemPercentual: null, quantidadeEstoque: 10, estoqueMinimo: 0, abaixoDoMinimo: false, ativo: true,
};

function simulacao(parcial: Partial<Simulacao>): Simulacao {
  return {
    subtotal: 200, descontoManual: 0, descontoPix: 0, total: 200, totalSePix: 190, totalRecebido: 0, restante: 200,
    troco: 0, totalTaxas: 0, itens: [], pagamentos: [], pendencias: [], avisos: [], acrescimo: 0, ...parcial,
  };
}

describe('PDV', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      imports: [Pdv],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  it('envia apenas produto e quantidade (o preço vem do servidor) e só libera com pagamento completo', async () => {
    const fixture = TestBed.createComponent(Pdv);
    fixture.detectChanges(); // dispara ngOnInit
    const pdv = fixture.componentInstance as unknown as {
      adicionar(p: Produto): void; adicionarPagamento(f: string): void; podeFinalizar(): boolean;
      alternarDescontoPix(ativo: boolean): void; pagamentos(): { valor: number }[];
    };
    http.expectOne('/api/vendas/parametros').flush({
      descontoPixPercentual: 5, descontoMaximoVendedorPercentual: 10, maximoParcelasCredito: 12, taxas: [],
      nomeEmpresa: 'Loja', documentoEmpresa: '',
    });

    pdv.adicionar(produto);
    pdv.adicionar(produto); // mesmo produto: soma quantidade
    vi.advanceTimersByTime(300);

    const req = http.expectOne('/api/vendas/simular');
    expect(req.request.body.itens).toEqual([{ produtoId: 'p1', quantidade: 2 }]);
    expect(JSON.stringify(req.request.body)).not.toContain('preco');
    req.flush(simulacao({ pendencias: ['Informe a forma de pagamento.'] }));
    expect(pdv.podeFinalizar()).toBe(false);

    // PIX começa SEM o desconto (opcional): valor cheio.
    pdv.adicionarPagamento('Pix');
    vi.advanceTimersByTime(300);
    const semDesconto = http.expectOne('/api/vendas/simular');
    expect(semDesconto.request.body.pagamentos).toEqual([{ forma: 'Pix', valor: 200, parcelas: 1 }]);
    expect(semDesconto.request.body.aplicarDescontoPix).toBe(false);
    semDesconto.flush(simulacao({ totalRecebido: 200, restante: 0 }));
    expect(pdv.podeFinalizar()).toBe(true);

    // Ligando o desconto: o servidor recalcula e o pagamento acompanha o novo total.
    pdv.alternarDescontoPix(true);
    vi.advanceTimersByTime(300);
    const comDesconto = http.expectOne('/api/vendas/simular');
    expect(comDesconto.request.body.aplicarDescontoPix).toBe(true);
    comDesconto.flush(simulacao({ descontoPix: 10, total: 190, totalRecebido: 200, restante: 0 }));
    expect(pdv.pagamentos()[0].valor).toBe(190);
    vi.advanceTimersByTime(300);
    http.expectOne('/api/vendas/simular').flush(simulacao({ descontoPix: 10, total: 190, totalRecebido: 190, restante: 0 }));
    expect(pdv.podeFinalizar()).toBe(true);
  });

  it('cliente é obrigatório: escolher o cliente refaz a simulação e libera a venda', () => {
    const fixture = TestBed.createComponent(Pdv);
    fixture.detectChanges();
    const pdv = fixture.componentInstance as unknown as {
      adicionar(p: Produto): void; podeFinalizar(): boolean;
      definirCliente(c: { id: string; nome: string; documento: string | null } | null): void;
    };
    http.expectOne('/api/vendas/parametros').flush({
      descontoPixPercentual: 5, descontoMaximoVendedorPercentual: 10, maximoParcelasCredito: 12, taxas: [],
      nomeEmpresa: 'Loja', documentoEmpresa: '',
    });

    pdv.adicionar(produto);
    vi.advanceTimersByTime(300);
    const semCliente = http.expectOne('/api/vendas/simular');
    expect(semCliente.request.body.clienteId).toBeNull();
    semCliente.flush(simulacao({ pendencias: ['Selecione o cliente da venda.'] }));
    expect(pdv.podeFinalizar()).toBe(false);

    pdv.definirCliente({ id: 'c1', nome: 'Maria', documento: null });
    vi.advanceTimersByTime(300);
    const comCliente = http.expectOne('/api/vendas/simular');
    expect(comCliente.request.body.clienteId).toBe('c1');
    comCliente.flush(simulacao({ totalRecebido: 200, restante: 0 }));
    expect(pdv.podeFinalizar()).toBe(true);
  });
});
