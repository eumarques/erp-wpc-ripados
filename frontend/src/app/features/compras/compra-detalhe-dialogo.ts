import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { CompraDetalhe, ComprasService } from './compras.service';

@Component({
  selector: 'app-compra-detalhe-dialogo',
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatProgressBarModule],
  template: `
    @if (compra(); as c) {
      <h2 mat-dialog-title>Compra nº {{ c.numero }}
        <span class="selo" [class.sucesso]="c.status === 'Recebida'" [class.perigo]="c.status === 'Cancelada'">{{ c.status === 'Recebida' ? 'Recebida' : 'Cancelada' }}</span></h2>
      <mat-dialog-content>
        <p class="texto-secundario">{{ c.data | date: 'dd/MM/yyyy' }} · {{ c.fornecedorNome }}
          @if (c.numeroNotaFiscal) { · NF {{ c.numeroNotaFiscal }} } @if (c.usuarioNome) { · por {{ c.usuarioNome }} }</p>
        @if (c.status === 'Cancelada') {
          <p class="aviso-cancelada">Cancelada em {{ c.canceladaEm | date: 'dd/MM/yyyy HH:mm' }} por {{ c.canceladaPorNome }}. Motivo: {{ c.motivoCancelamento }}</p>
        }
        <table class="tabela">
          <thead><tr><th>Produto</th><th class="numero">Qtd.</th><th class="numero">Custo un.</th><th class="numero">Total</th></tr></thead>
          <tbody>@for (i of c.itens; track i.produtoId) {
            <tr><td><code>{{ i.sku }}</code> {{ i.nome }}</td><td class="numero">{{ i.quantidade }}</td>
              <td class="numero">{{ i.custoUnitario | currency }}</td><td class="numero">{{ i.total | currency }}</td></tr>
          }</tbody>
          <tfoot><tr><td colspan="3">Total</td><td class="numero">{{ c.total | currency }}</td></tr></tfoot>
        </table>
        <h3>{{ c.condicao === 'AVista' ? 'Pagamento à vista' : 'Parcelas (contas a pagar)' }}</h3>
        <table class="tabela">
          <tbody>@for (p of c.parcelas; track p.id) {
            <tr><td>{{ p.parcela }}/{{ p.totalParcelas }}</td><td>vence {{ p.vencimento | date: 'dd/MM/yyyy' }}</td>
              <td class="numero">{{ p.valor | currency }}</td>
              <td class="numero"><span class="selo" [class.sucesso]="p.status === 'Quitada'" [class.alerta]="p.status === 'Aberta'">{{ p.status }}</span></td></tr>
          }</tbody>
        </table>
        @if (c.observacao) { <p><strong>Observação:</strong> {{ c.observacao }}</p> }
        @if (cancelando()) {
          <p>Cancelar devolve as mercadorias (saída do estoque) e cancela/estorna o pagamento. O custo médio não é recalculado.</p>
          <mat-form-field class="campo-largo"><mat-label>Motivo do cancelamento</mat-label>
            <textarea matInput [formControl]="motivo" rows="2" maxlength="500"></textarea>
            <mat-error>Mínimo de 5 caracteres.</mat-error></mat-form-field>
        }
        @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        @if (cancelando()) {
          <button mat-button type="button" (click)="cancelando.set(false)">Voltar</button>
          <button mat-flat-button type="button" class="botao-perigo" (click)="cancelar()" [disabled]="processando()">Confirmar cancelamento</button>
        } @else {
          @if (podeCancelar && c.status === 'Recebida') {
            <button mat-stroked-button type="button" class="botao-perigo esquerda" (click)="cancelando.set(true)"><mat-icon>block</mat-icon> Cancelar compra</button>
          }
          <button mat-flat-button type="button" (click)="fechar()">Fechar</button>
        }
      </mat-dialog-actions>
    } @else {
      <mat-dialog-content>@if (erro()) { <p class="erro-formulario">{{ erro() }}</p> } @else { <mat-progress-bar mode="indeterminate" /> }</mat-dialog-content>
    }
  `,
  styles: `h2 { display: flex; align-items: center; gap: 12px; } h3 { font-size: 14px; font-weight: 600; margin: 16px 0 4px; }
    .tabela { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums;
      th, td { padding: 6px 4px; border-bottom: 1px solid var(--mat-sys-outline-variant); text-align: left; }
      th { font-size: 12px; color: var(--mat-sys-on-surface-variant); } .numero { text-align: right; } tfoot td { font-weight: 700; } }
    .aviso-cancelada { padding: 10px 12px; border-radius: 8px; background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
    .esquerda { margin-right: auto; }`,
})
export class CompraDetalheDialogo implements OnInit {
  private readonly servico = inject(ComprasService);
  private readonly snack = inject(MatSnackBar);
  private readonly ref = inject(MatDialogRef<CompraDetalheDialogo, boolean>);
  private readonly id = inject<string>(MAT_DIALOG_DATA);
  protected readonly podeCancelar = inject(SessaoService).pode(Permissao.ComprasCancelar);
  protected readonly compra = signal<CompraDetalhe | null>(null);
  protected readonly cancelando = signal(false);
  protected readonly processando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly motivo = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(5)] });
  private alterou = false;

  async ngOnInit(): Promise<void> {
    try { this.compra.set(await firstValueFrom(this.servico.obter(this.id))); } catch (e) { this.erro.set(mensagemErro(e)); }
  }

  protected async cancelar(): Promise<void> {
    this.motivo.markAsTouched();
    if (this.motivo.invalid || this.processando()) return;
    this.processando.set(true);
    this.erro.set(null);
    try {
      this.compra.set(await firstValueFrom(this.servico.cancelar(this.id, this.motivo.value.trim())));
      this.cancelando.set(false);
      this.alterou = true;
      this.snack.open('Compra cancelada. Estoque e pagamentos estornados.', 'OK', { duration: 5000 });
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.processando.set(false);
    }
  }

  protected fechar(): void { this.ref.close(this.alterou); }
}
