import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { Categoria, Produto, ProdutosService } from './produtos.service';

export interface ProdutoDialogoDados { produto: Produto | null; categorias: Categoria[]; podeAjustar: boolean; }

@Component({
  selector: 'app-produto-dialogo',
  imports: [CurrencyPipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule],
  templateUrl: './produto-dialogo.html',
  styles: `form { padding-top: 8px; } .lucro { margin: 0 0 8px; } .negativa { color: var(--mat-sys-error); }`,
})
export class ProdutoDialogo {
  private readonly ref = inject(MatDialogRef<ProdutoDialogo, boolean>);
  private readonly servico = inject(ProdutosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly dados = inject<ProdutoDialogoDados>(MAT_DIALOG_DATA);
  protected readonly edicao = !!this.dados.produto;
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);
  /** Produto cujo nome não é a própria cor (cadastro antigo ou nome próprio): o nome é preservado na edição. */
  protected readonly nomeProprio = this.dados.produto && this.dados.produto.nome !== (this.dados.produto.codigoCor ?? '')
    ? this.dados.produto.nome : null;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    sku: [this.dados.produto?.sku ?? '', [Validators.required, Validators.maxLength(50), Validators.pattern(/^[A-Za-z0-9._\-/]+$/)]],
    codigoCor: [this.dados.produto?.codigoCor ?? '', this.nomeProprio ? [Validators.maxLength(50)] : [Validators.required, Validators.maxLength(50)]],
    unidadesPorCaixa: [this.dados.produto?.unidadesPorCaixa ?? (null as number | null), [Validators.min(1), Validators.max(10000), Validators.pattern(/^\d+$/)]],
    categoriaId: [this.dados.produto?.categoriaId ?? '', Validators.required],
    custoAquisicao: [this.dados.produto?.custoAquisicao ?? 0, [Validators.required, Validators.min(0), Validators.max(9999999)]],
    precoVenda: [this.dados.produto?.precoVenda ?? 0, [Validators.required, Validators.min(0), Validators.max(9999999)]],
    estoqueMinimo: [this.dados.produto?.estoqueMinimo ?? 0, [Validators.required, Validators.min(0), Validators.pattern(/^\d+$/)]],
    estoqueInicial: [0, [Validators.min(0), Validators.pattern(/^\d+$/)]],
  });

  private readonly valores = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });
  protected readonly temPreco = computed(() => (this.valores().precoVenda ?? 0) > 0);
  protected readonly lucro = computed(() => (this.valores().precoVenda ?? 0) - (this.valores().custoAquisicao ?? 0));

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    const dados = {
      sku: v.sku.trim(), nome: this.nomeProprio, codigoCor: v.codigoCor.trim() || null, unidadesPorCaixa: v.unidadesPorCaixa ? Number(v.unidadesPorCaixa) : null, categoriaId: v.categoriaId,
      custoAquisicao: Number(v.custoAquisicao), precoVenda: Number(v.precoVenda), estoqueMinimo: Number(v.estoqueMinimo),
    };
    this.salvando.set(true);
    this.erro.set(null);
    try {
      if (this.dados.produto) await firstValueFrom(this.servico.atualizar(this.dados.produto.id, dados));
      else await firstValueFrom(this.servico.criar({ ...dados, estoqueInicial: Number(v.estoqueInicial) || 0 }));
      this.snack.open(this.edicao ? 'Produto atualizado.' : 'Produto cadastrado.', 'OK', { duration: 4000 });
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
