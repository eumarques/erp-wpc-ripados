import { filtrarProdutos } from './filtro-produtos';

const catalogo = [
  { sku: '1101', nome: 'Branco Polar' },
  { sku: '251', nome: 'Cinza Claro' },
  { sku: '1038', nome: 'Cinza Titanium' },
  { sku: 'ZB-002', nome: 'Freijó Escuro' },
  { sku: '1031', nome: 'Natural Claro' },
  { sku: 'PRESILHA', nome: 'Presilha de fixação' },
];
const skus = (texto: string) => filtrarProdutos(catalogo, texto).map(p => p.sku);

describe('filtrarProdutos', () => {
  it('código exato vem primeiro', () => {
    expect(skus('251')[0]).toBe('251');
    expect(skus('presilha')).toEqual(['PRESILHA']);
  });

  it('busca por nome, sem diferenciar acento nem maiúsculas', () => {
    expect(skus('freijo')).toEqual(['ZB-002']);
    expect(skus('CINZA')).toEqual(['251', '1038']);
  });

  it('nome começando vem antes de conter no meio', () => {
    expect(skus('claro')).toEqual(['251', '1031']); // "Cinza Claro" e "Natural Claro" (palavra começa)
    // "Titanium" começa com "ti"; "Batida" só contém — vem depois, mesmo sendo antes na ordem alfabética.
    expect(filtrarProdutos([{ sku: '1', nome: 'Batida' },{ sku: '2', nome: 'Titanium' }], 'ti').map(p => p.sku)).toEqual(['2', '1']);
  });

  it('vazio não retorna nada; respeita o limite', () => {
    expect(skus('  ')).toEqual([]);
    expect(filtrarProdutos(catalogo, 'a', 2)).toHaveLength(2);
  });
});
