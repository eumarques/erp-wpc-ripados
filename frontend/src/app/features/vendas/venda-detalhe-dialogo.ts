import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { catchError, debounceTime, distinctUntilChanged, firstValueFrom, of, switchMap } from 'rxjs';
import { CadastrosService, ClienteResumo } from '../cadastros/cadastros.service';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { FormaPagamento, ROTULO_FORMA, VendaDetalhe, VendasService } from './vendas.service';

@Component({
  selector: 'app-venda-detalhe-dialogo',
  imports: [
    CurrencyPipe, DatePipe, DecimalPipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule,
    MatIconModule, MatInputModule, MatProgressBarModule, MatAutocompleteModule,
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

  // Vínculo de cliente em venda antiga sem cliente.
  private readonly cadastros = inject(CadastrosService);
  protected readonly buscaCliente = new FormControl<string | ClienteResumo>('', { nonNullable: true });
  protected readonly sugestoesClientes = signal<ClienteResumo[]>([]);
  protected readonly nomeCliente = (c: ClienteResumo | string | null): string => typeof c === 'string' ? c : c?.nome ?? '';

  constructor() {
    this.buscaCliente.valueChanges.pipe(
      debounceTime(250),
      distinctUntilChanged(),
      switchMap(t => typeof t !== 'string' || t.trim().length < 2 ? of(null)
        : this.cadastros.clientes({ busca: t.trim(), ativo: true, tamanho: 6 }).pipe(catchError(() => of(null)))),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe(r => this.sugestoesClientes.set(r?.itens ?? []));
  }

  protected async vincularCliente(c: ClienteResumo): Promise<void> {
    if (this.processando()) return;
    this.processando.set(true);
    this.erro.set(null);
    try {
      this.venda.set(await firstValueFrom(this.servico.vincularCliente(this.id, c.id)));
      this.alterou = true;
      this.snack.open(`Cliente ${c.nome} vinculado à venda.`, 'OK', { duration: 4000 });
    } catch (e) {
      this.erro.set(mensagemErro(e));
      this.buscaCliente.setValue('');
    } finally {
      this.processando.set(false);
    }
  }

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
