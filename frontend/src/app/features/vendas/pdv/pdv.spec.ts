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

    // PIX sozinho já entra com o valor com desconto.
    pdv.adicionarPagamento('Pix');
    vi.advanceTimersByTime(300);
    const comPix = http.expectOne('/api/vendas/simular');
    expect(comPix.request.body.pagamentos).toEqual([{ forma: 'Pix', valor: 190, parcelas: 1 }]);
    comPix.flush(simulacao({ descontoPix: 10, total: 190, totalRecebido: 190, restante: 0 }));
    expect(pdv.podeFinalizar()).toBe(true);
  });
});
