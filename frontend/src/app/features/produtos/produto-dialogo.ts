import { Component, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { reduzirImagem } from '../../core/imagem';
import { Categoria, Produto, ProdutosService, urlFoto } from './produtos.service';

export interface ProdutoDialogoDados { produto: Produto | null; categorias: Categoria[]; podeAjustar: boolean; }

@Component({
  selector: 'app-produto-dialogo',
  imports: [CurrencyPipe, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatIconModule],
  templateUrl: './produto-dialogo.html',
  styles: `form { padding-top: 8px; } .lucro { margin: 0 0 8px; } .negativa { color: var(--mat-sys-error); }
    .foto { display: flex; align-items: center; gap: 16px; margin: 4px 0 12px; }
    .foto img, .sem-foto { width: 96px; height: 96px; border-radius: 12px; object-fit: cover; flex: none;
      border: 1px solid var(--mat-sys-outline-variant); }
    .sem-foto { display: grid; place-items: center; color: var(--mat-sys-outline); background: var(--mat-sys-surface-container); }
    .foto-acoes { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .foto-acoes .texto-secundario { flex-basis: 100%; font-size: 12px; }`,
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

  // Foto: só é enviada ao salvar (no cadastro novo, depois que o produto existe).
  protected readonly previa = signal<string | null>(this.dados.produto ? urlFoto(this.dados.produto) : null);
  private fotoNova: Blob | null = null;
  private fotoRemovida = false;

  protected async escolherFoto(input: HTMLInputElement): Promise<void> {
    const arquivo = input.files?.[0];
    input.value = ''; // permite escolher o mesmo arquivo de novo
    if (!arquivo) return;
    try {
      const r = await reduzirImagem(arquivo);
      this.fotoNova = r.blob;
      this.fotoRemovida = false;
      this.previa.set(r.previa);
    } catch (e) {
      this.erro.set(e instanceof Error ? e.message : 'Imagem inválida.');
    }
  }

  protected tirarFoto(): void {
    this.fotoNova = null;
    this.fotoRemovida = true;
    this.previa.set(null);
  }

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
      const salvo = this.dados.produto
        ? await firstValueFrom(this.servico.atualizar(this.dados.produto.id, dados))
        : await firstValueFrom(this.servico.criar({ ...dados, estoqueInicial: Number(v.estoqueInicial) || 0 }));
      try {
        if (this.fotoNova) await firstValueFrom(this.servico.salvarFoto(salvo.id, this.fotoNova));
        else if (this.fotoRemovida && this.dados.produto?.fotoVersao) await firstValueFrom(this.servico.removerFoto(salvo.id));
      } catch (e) {
        // O produto já foi salvo: avisa só da foto e fecha para não duplicar o cadastro.
        this.snack.open(`Produto salvo, mas a foto não: ${mensagemErro(e)}`, 'OK', { duration: 8000 });
        this.ref.close(true);
        return;
      }
      this.snack.open(this.edicao ? 'Produto atualizado.' : 'Produto cadastrado.', 'OK', { duration: 4000 });
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
