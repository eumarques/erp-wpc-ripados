import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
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
import { FormaPagamento, ROTULO_FORMA, VendaDetalhe, VendasService } from './vendas.service';

@Component({
  selector: 'app-venda-detalhe-dialogo',
  imports: [
    CurrencyPipe, DatePipe, DecimalPipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule,
    MatIconModule, MatInputModule, MatProgressBarModule,
  ],
  templateUrl: './venda-detalhe-dialogo.html',
  styleUrl: './venda-detalhe-dialogo.scss',
})
export class VendaDetalheDialogo implements OnInit {
  private readonly servico = inject(VendasService);
  private readonly snack = inject(MatSnackBar);
  private readonly ref = inject(MatDialogRef<VendaDetalheDialogo, boolean>);
  private readonly id = inject<string>(MAT_DIALOG_DATA);
  private readonly sessao = inject(SessaoService);

  protected readonly podeCancelar = this.sessao.pode(Permissao.VendasCancelar);
  protected readonly podeImprimir = this.sessao.pode(Permissao.VendasRealizar);
  protected readonly venda = signal<VendaDetalhe | null>(null);
  protected readonly cancelando = signal(false);
  protected readonly processando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly motivo = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(5), Validators.maxLength(500)] });
  private alterou = false;

  async ngOnInit(): Promise<void> {
    try {
      this.venda.set(await firstValueFrom(this.servico.obter(this.id)));
    } catch (e) {
      this.erro.set(mensagemErro(e));
    }
  }

  protected rotulo(f: FormaPagamento): string { return ROTULO_FORMA[f]; }

  protected imprimir(): void {
    window.open(`/comprovante/${this.id}`, '_blank', 'noopener,width=420,height=720');
  }

  protected async confirmarCancelamento(): Promise<void> {
    this.motivo.markAsTouched();
    if (this.motivo.invalid || this.processando()) return;
    this.processando.set(true);
    this.erro.set(null);
    try {
      this.venda.set(await firstValueFrom(this.servico.cancelar(this.id, this.motivo.value.trim())));
      this.cancelando.set(false);
      this.alterou = true;
      this.snack.open('Venda cancelada. Estoque e financeiro estornados.', 'OK', { duration: 5000 });
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.processando.set(false);
    }
  }

  protected fechar(): void { this.ref.close(this.alterou); }
}
