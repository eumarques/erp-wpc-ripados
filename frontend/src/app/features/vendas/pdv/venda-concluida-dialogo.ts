import { Component, inject } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { VendaDetalhe } from '../vendas.service';

@Component({
  selector: 'app-venda-concluida-dialogo',
  imports: [CurrencyPipe, MatButtonModule, MatDialogModule, MatIconModule],
  template: `
    <mat-dialog-content class="conteudo">
      <mat-icon class="ok">check_circle</mat-icon>
      <h2>Venda nº {{ dados.venda.numero }} concluída</h2>
      <p class="total">{{ dados.venda.total | currency }}</p>
      @if (dados.troco > 0) {
        <p class="troco">Troco: <strong>{{ dados.troco | currency }}</strong></p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="center">
      <button mat-stroked-button type="button" (click)="imprimir()"><mat-icon>print</mat-icon> Comprovante</button>
      <button mat-flat-button type="button" mat-dialog-close cdkFocusInitial>Nova venda</button>
    </mat-dialog-actions>
  `,
  styles: `
    .conteudo { text-align: center; padding-top: 16px; }
    .ok { font-size: 56px; width: 56px; height: 56px; color: var(--mat-sys-primary); }
    h2 { font: var(--mat-sys-title-large); margin: 8px 0; }
    .total { font: var(--mat-sys-headline-medium); margin: 0; }
    .troco { font: var(--mat-sys-title-medium); color: var(--mat-sys-primary); }
  `,
})
export class VendaConcluidaDialogo {
  protected readonly dados = inject<{ venda: VendaDetalhe; troco: number }>(MAT_DIALOG_DATA);

  protected imprimir(): void {
    window.open(`/comprovante/${this.dados.venda.id}`, '_blank', 'noopener,width=420,height=720');
  }
}
