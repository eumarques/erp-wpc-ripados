import { Component, OnInit, inject, input, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { ParametrosVenda, ROTULO_FORMA, VendaDetalhe, VendasService, FormaPagamento } from './vendas.service';

/** Comprovante não fiscal, em largura de bobina (80 mm), aberto em janela própria para impressão. */
@Component({
  selector: 'app-comprovante',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, MatButtonModule, MatIconModule],
  template: `
    <div class="barra nao-imprimir">
      <button mat-flat-button type="button" (click)="imprimir()" [disabled]="!venda()"><mat-icon>print</mat-icon> Imprimir / Salvar PDF</button>
      <button mat-button type="button" (click)="fechar()">Fechar</button>
    </div>
    <p class="dica nao-imprimir">Para salvar no computador, escolha <strong>"Salvar como PDF"</strong> em Destino na tela de impressão.</p>
    @if (erro()) { <p class="erro-formulario">{{ erro() }}</p> }
    @if (venda(); as v) {
      <article class="cupom">
        <header>
          <strong>{{ empresa()?.nomeEmpresa }}</strong>
          @if (empresa()?.documentoEmpresa) { <span>CNPJ {{ empresa()?.documentoEmpresa }}</span> }
          <span class="separador">COMPROVANTE DE VENDA — NÃO É DOCUMENTO FISCAL</span>
          <span>Venda nº {{ v.numero }} · {{ v.data | date: 'dd/MM/yyyy HH:mm' }}</span>
          <span>Vendedor: {{ v.vendedorNome }}</span>
          @if (v.clienteNome) { <span>Cliente: {{ v.clienteNome }}</span> }
          @if (v.status === 'Cancelada') { <span class="cancelada">*** VENDA CANCELADA ***</span> }
        </header>
        <table>
          <tbody>
            @for (i of v.itens; track i.produtoId) {
              <tr><td colspan="2">{{ i.nome }} <small>({{ i.sku }})</small></td></tr>
              <tr>
                <td>{{ i.quantidade | number }} × {{ i.precoUnitario | currency }}</td>
                <td class="d">{{ i.quantidade * i.precoUnitario | currency }}</td>
              </tr>
            }
          </tbody>
        </table>
        <div class="linha"><span>Subtotal</span><span>{{ v.subtotal | currency }}</span></div>
        @if (v.desconto - v.descontoPix > 0) {
          <div class="linha"><span>Desconto</span><span>−{{ v.desconto - v.descontoPix | currency }}</span></div>
        }
        @if (v.descontoPix > 0) { <div class="linha"><span>Desconto PIX</span><span>−{{ v.descontoPix | currency }}</span></div> }
        @if (v.acrescimo > 0) { <div class="linha"><span>Acréscimo crédito {{ v.pagamentos[0]?.parcelas }}x</span><span>+{{ v.acrescimo | currency }}</span></div> }
        <div class="linha total"><span>TOTAL</span><span>{{ v.total | currency }}</span></div>
        @for (p of v.pagamentos; track $index) {
          <div class="linha">
            <span>{{ rotulo(p.forma) }}{{ p.parcelas > 1 ? ' ' + p.parcelas + 'x' : '' }}</span>
            <span>{{ p.valor + p.troco | currency }}</span>
          </div>
          @if (p.troco > 0) { <div class="linha"><span>Troco</span><span>{{ p.troco | currency }}</span></div> }
        }
        @if (v.observacao) { <p class="obs">Obs.: {{ v.observacao }}</p> }
        <footer>Obrigado pela preferência!</footer>
      </article>
    }
  `,
  styles: `
    :host { display: block; background: #fff; color: #000; min-height: 100vh; }
    .barra { display: flex; gap: 8px; padding: 12px; justify-content: center; }
    .dica { margin: 0 12px 8px; text-align: center; font-size: 12px; color: #555; }
    .cupom { width: 72mm; margin: 0 auto; padding: 4mm; font: 12px/1.35 ui-monospace, 'Courier New', monospace; }
    header { display: flex; flex-direction: column; align-items: center; text-align: center; gap: 2px; margin-bottom: 8px; }
    header strong { font-size: 14px; }
    .separador { border-top: 1px dashed #000; border-bottom: 1px dashed #000; padding: 4px 0; margin: 4px 0; width: 100%; font-size: 10px; }
    .cancelada { font-weight: bold; margin-top: 4px; }
    table { width: 100%; border-collapse: collapse; border-bottom: 1px dashed #000; margin-bottom: 6px; }
    td { padding: 1px 0; vertical-align: top; } .d { text-align: right; white-space: nowrap; }
    .linha { display: flex; justify-content: space-between; }
    .total { font-weight: bold; font-size: 14px; border-top: 1px dashed #000; margin: 4px 0; padding-top: 4px; }
    .obs { margin: 6px 0; } footer { text-align: center; margin-top: 10px; border-top: 1px dashed #000; padding-top: 6px; }
    @media print { .nao-imprimir { display: none; } @page { size: 80mm auto; margin: 0; } }
  `,
})
export class Comprovante implements OnInit {
  private readonly vendas = inject(VendasService);
  readonly id = input.required<string>();
  protected readonly venda = signal<VendaDetalhe | null>(null);
  protected readonly empresa = signal<ParametrosVenda | null>(null);
  protected readonly erro = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      const [venda, empresa] = await Promise.all([
        firstValueFrom(this.vendas.obter(this.id())), firstValueFrom(this.vendas.parametros()),
      ]);
      this.venda.set(venda);
      this.empresa.set(empresa);
      // O título vira o nome sugerido do PDF: "Comprovante venda 12 - 01-12-2026".
      const data = new Date(venda.data).toLocaleDateString('pt-BR').replace(/\//g, '-');
      document.title = `Comprovante venda ${venda.numero} - ${data}`;
      setTimeout(() => window.print(), 300);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    }
  }

  protected rotulo(f: FormaPagamento): string { return ROTULO_FORMA[f]; }
  protected imprimir(): void { window.print(); }
  protected fechar(): void { window.close(); }
}
