import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { FormaPagamento, ROTULO_FORMA } from '../vendas/vendas.service';
import { Categoria, Conta, FinanceiroService, TipoCategoria, TipoConta, TipoLancamento } from './financeiro.service';

const PROVEDORES = [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }];
const MODULOS = [ReactiveFormsModule, MatButtonModule, MatButtonToggleModule, MatDatepickerModule, MatDialogModule,
  MatFormFieldModule, MatInputModule, MatSelectModule];

/** Nova conta a pagar/receber (com parcelamento) ou novo lançamento avulso no fluxo de caixa. */
@Component({
  selector: 'app-nova-conta-dialogo',
  providers: PROVEDORES,
  imports: MODULOS,
  template: `
    <h2 mat-dialog-title>{{ titulo }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-conta" (ngSubmit)="salvar()" class="form">
        @if (d.modo === 'lancamento') {
          <mat-button-toggle-group formControlName="tipo" aria-label="Tipo" class="tipo" (change)="form.controls.categoriaFinanceiraId.setValue('')">
            <mat-button-toggle value="Saida">Despesa</mat-button-toggle><mat-button-toggle value="Entrada">Receita</mat-button-toggle>
          </mat-button-toggle-group>
        }
        <mat-form-field class="campo-largo"><mat-label>Descrição</mat-label>
          <input matInput formControlName="descricao" maxlength="180" required placeholder="Ex.: Aluguel de dezembro, energia elétrica" />
          <mat-error>Informe a descrição.</mat-error></mat-form-field>
        <div class="linha-campos">
          <mat-form-field><mat-label>Categoria</mat-label>
            <mat-select formControlName="categoriaFinanceiraId" required>
              @for (c of categoriasFiltradas(); track c.id) { <mat-option [value]="c.id">{{ c.nome }}</mat-option> }
            </mat-select><mat-error>Selecione a categoria.</mat-error></mat-form-field>
          <mat-form-field><mat-label>{{ d.modo === 'lancamento' ? 'Valor' : 'Valor total' }}</mat-label><span matTextPrefix>R$&nbsp;</span>
            <input matInput type="number" inputmode="decimal" min="0.01" step="0.01" formControlName="valor" required />
            <mat-error>Valor inválido.</mat-error></mat-form-field>
        </div>
        <div class="linha-campos">
          <mat-form-field><mat-label>{{ d.modo === 'lancamento' ? 'Data' : '1º vencimento' }}</mat-label>
            <input matInput [matDatepicker]="dp" formControlName="data" [max]="d.modo === 'lancamento' ? hoje : null" required />
            <mat-datepicker-toggle matIconSuffix [for]="dp" /><mat-datepicker #dp /></mat-form-field>
          @if (d.modo === 'lancamento') {
            <mat-form-field><mat-label>Forma</mat-label><mat-select formControlName="forma">
              @for (f of formas; track f[0]) { <mat-option [value]="f[0]">{{ f[1] }}</mat-option> }
            </mat-select></mat-form-field>
          } @else {
            <mat-form-field><mat-label>Parcelas</mat-label><mat-select formControlName="parcelas">
              @for (n of [1,2,3,4,5,6,7,8,9,10,11,12]; track n) { <mat-option [value]="n">{{ n }}x</mat-option> }
            </mat-select><mat-hint>Mensais a partir do 1º vencimento.</mat-hint></mat-form-field>
          }
        </div>
        @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-conta" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
  styles: `.form { padding-top: 8px; } .tipo { margin-bottom: 14px; }`,
})
export class NovaContaDialogo implements OnInit {
  protected readonly d = inject<{ modo: 'conta' | 'lancamento'; tipo?: TipoConta }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<NovaContaDialogo, boolean>);
  private readonly servico = inject(FinanceiroService);
  protected readonly hoje = new Date();
  protected readonly formas = Object.entries(ROTULO_FORMA) as [FormaPagamento, string][];
  protected readonly categorias = signal<Categoria[]>([]);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly titulo = this.d.modo === 'lancamento' ? 'Novo lançamento avulso'
    : this.d.tipo === 'pagar' ? 'Nova conta a pagar' : 'Nova conta a receber';

  protected readonly form = inject(FormBuilder).nonNullable.group({
    tipo: ['Saida' as TipoLancamento],
    descricao: ['', [Validators.required, Validators.maxLength(180)]],
    categoriaFinanceiraId: ['', Validators.required],
    valor: [null as number | null, [Validators.required, Validators.min(0.01)]],
    data: [new Date() as Date | null, Validators.required],
    parcelas: [1],
    forma: ['Pix' as FormaPagamento],
  });

  async ngOnInit(): Promise<void> {
    try { this.categorias.set((await firstValueFrom(this.servico.categorias())).filter(c => c.ativo && !c.sistema)); }
    catch (e) { this.erro.set(mensagemErro(e)); }
  }

  protected categoriasFiltradas(): Categoria[] {
    const tipo: TipoCategoria = this.d.modo === 'lancamento'
      ? (this.form.controls.tipo.value === 'Entrada' ? 'Receita' : 'Despesa')
      : (this.d.tipo === 'pagar' ? 'Despesa' : 'Receita');
    return this.categorias().filter(c => c.tipo === tipo);
  }

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    this.salvando.set(true);
    this.erro.set(null);
    try {
      if (this.d.modo === 'lancamento')
        await firstValueFrom(this.servico.novoLancamento({ tipo: v.tipo, categoriaFinanceiraId: v.categoriaFinanceiraId, valor: Number(v.valor),
          descricao: v.descricao.trim(), forma: v.forma, data: dataIso(v.data) }));
      else
        await firstValueFrom(this.servico.criarConta(this.d.tipo!, { descricao: v.descricao.trim(), categoriaFinanceiraId: v.categoriaFinanceiraId,
          valor: Number(v.valor), vencimento: dataIso(v.data)!, parcelas: v.parcelas }));
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}

/** Quitação de conta: valor (permite juros/desconto), data e forma. */
@Component({
  selector: 'app-quitar-dialogo',
  providers: PROVEDORES,
  imports: [...MODULOS, CurrencyPipe, DatePipe],
  template: `
    <h2 mat-dialog-title>{{ d.tipo === 'pagar' ? 'Registrar pagamento' : 'Registrar recebimento' }}</h2>
    <mat-dialog-content>
      <p class="texto-secundario">{{ d.conta.descricao }} · vence {{ d.conta.vencimento | date: 'dd/MM/yyyy' }} · {{ d.conta.valor | currency }}</p>
      <form [formGroup]="form" id="form-quitar" (ngSubmit)="salvar()">
        <div class="linha-campos">
          <mat-form-field><mat-label>Valor {{ d.tipo === 'pagar' ? 'pago' : 'recebido' }}</mat-label><span matTextPrefix>R$&nbsp;</span>
            <input matInput type="number" inputmode="decimal" min="0.01" step="0.01" formControlName="valor" required />
            <mat-hint>Ajuste se houver juros ou desconto.</mat-hint></mat-form-field>
          <mat-form-field><mat-label>Data</mat-label><input matInput [matDatepicker]="dp" formControlName="data" [max]="hoje" required />
            <mat-datepicker-toggle matIconSuffix [for]="dp" /><mat-datepicker #dp /></mat-form-field>
        </div>
        <mat-form-field class="campo-largo"><mat-label>Forma</mat-label><mat-select formControlName="forma">
          @for (f of formas; track f[0]) { <mat-option [value]="f[0]">{{ f[1] }}</mat-option> }
        </mat-select>@if (form.controls.forma.value === 'Dinheiro') { <mat-hint>Em dinheiro, é preciso ter o caixa aberto.</mat-hint> }</mat-form-field>
        @if (erro()) { <p class="erro-formulario" role="alert">{{ erro() }}</p> }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-quitar" [disabled]="salvando()">Confirmar</button>
    </mat-dialog-actions>
  `,
})
export class QuitarDialogo {
  protected readonly d = inject<{ tipo: TipoConta; conta: Conta }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<QuitarDialogo, boolean>);
  private readonly servico = inject(FinanceiroService);
  protected readonly hoje = new Date();
  protected readonly formas = Object.entries(ROTULO_FORMA) as [FormaPagamento, string][];
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    valor: [this.d.conta.valor as number | null, [Validators.required, Validators.min(0.01)]],
    data: [new Date() as Date | null, Validators.required],
    forma: ['Pix' as FormaPagamento],
  });

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await firstValueFrom(this.servico.quitar(this.d.tipo, this.d.conta.id, Number(v.valor), v.forma, dataIso(v.data)));
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
