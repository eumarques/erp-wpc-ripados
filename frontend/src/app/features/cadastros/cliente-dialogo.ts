import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { documentoValido, formatarDocumento, formatarTelefone, somenteDigitos, telefoneValido } from '../../core/formatacao';
import { mensagemErro } from '../../core/http/erros';
import { Mascara } from '../../core/mascara';
import { EnderecoCampos, grupoEndereco } from '../../shared/endereco-campos';
import { PedirDadosCliente } from '../../shared/pedir-dados-cliente';
import { CadastrosService, Cliente, TipoPessoa, enderecoParaApi } from './cadastros.service';

/** Dados: id do cliente para editar, ou null para cadastrar (também usado pelo PDV). Retorna o Cliente salvo. */
@Component({
  selector: 'app-cliente-dialogo',
  imports: [
    ReactiveFormsModule, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatDialogModule, MatExpansionModule,
    MatFormFieldModule, MatInputModule, MatProgressBarModule, MatSlideToggleModule, EnderecoCampos, PedirDadosCliente, Mascara,
  ],
  templateUrl: './cliente-dialogo.html',
  styles: `form { padding-top: 8px; } .tipo { margin-bottom: 16px; } mat-expansion-panel { margin: 4px 0 12px; box-shadow: none !important; border: 1px solid var(--mat-sys-outline-variant); }
    .lgpd { display: block; margin: 4px 0; } .ajuda { margin: 0 0 8px 32px; font-size: 12px; } .pedir-dados { margin-right: auto; }`,
})
export class ClienteDialogo implements OnInit {
  private readonly ref = inject(MatDialogRef<ClienteDialogo, Cliente>);
  private readonly servico = inject(CadastrosService);
  private readonly snack = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);
  protected readonly id = inject<string | null>(MAT_DIALOG_DATA);
  protected readonly carregando = signal(!!this.id);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    tipoPessoa: ['Fisica' as TipoPessoa],
    nome: ['', [Validators.required, Validators.maxLength(150)]],
    documento: ['', documentoValido],
    inscricaoEstadual: ['', Validators.pattern(/^\s*(isento|[\d.\-/ ]{2,20})\s*$/i)],
    telefone: ['', telefoneValido],
    email: ['', [Validators.email, Validators.maxLength(150)]],
    observacoes: ['', Validators.maxLength(1000)],
    consentimentoLgpd: [false],
    ativo: [true],
  });
  protected readonly endereco = grupoEndereco(this.fb);

  async ngOnInit(): Promise<void> {
    if (!this.id) return;
    try {
      const c = await firstValueFrom(this.servico.cliente(this.id));
      this.form.patchValue({
        tipoPessoa: c.tipoPessoa, nome: c.nome, documento: formatarDocumento(c.documento),
        inscricaoEstadual: c.inscricaoEstadual ?? '', telefone: formatarTelefone(c.telefone),
        email: c.email ?? '', observacoes: c.observacoes ?? '', consentimentoLgpd: !!c.consentimentoLgpdEm, ativo: c.ativo,
      });
      this.endereco.patchValue(c.endereco);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  protected async salvar(): Promise<void> {
    // IE escondida (pessoa física) não pode travar o formulário com um valor digitado antes de trocar o tipo.
    if (this.form.controls.tipoPessoa.value !== 'Juridica') this.form.controls.inscricaoEstadual.setValue('');
    this.form.markAllAsTouched();
    this.endereco.markAllAsTouched();
    if (this.form.invalid || this.endereco.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    const dados = {
      nome: v.nome.trim(), tipoPessoa: v.tipoPessoa, documento: somenteDigitos(v.documento) || null,
      // Pessoa física não tem IE: o campo some da tela e não é enviado.
      inscricaoEstadual: v.tipoPessoa === 'Juridica' ? v.inscricaoEstadual.trim() || null : null,
      telefone: somenteDigitos(v.telefone) || null, email: v.email.trim() || null, observacoes: v.observacoes.trim() || null,
      consentimentoLgpd: v.consentimentoLgpd, ativo: v.ativo, endereco: enderecoParaApi(this.endereco.getRawValue()),
    };
    this.salvando.set(true);
    this.erro.set(null);
    try {
      const c = await firstValueFrom(this.id ? this.servico.atualizarCliente(this.id, dados) : this.servico.criarCliente(dados));
      this.snack.open(this.id ? 'Cliente atualizado.' : 'Cliente cadastrado.', 'OK', { duration: 4000 });
      this.ref.close(c);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
