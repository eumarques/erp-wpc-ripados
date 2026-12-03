import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { agruparPermissoes } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { senhaForte } from '../../core/validadores';
import { Usuario, UsuariosService } from './usuarios.service';

export interface UsuarioDialogoDados { usuario: Usuario | null; catalogo: string[]; /** Ex.: "vendedor" → "Novo vendedor". */ tipo?: string; }

/** Permissões sugeridas ao criar um vendedor (mesmo padrão do backend). */
const PADRAO_VENDEDOR = [
  'Produtos.Visualizar', 'Estoque.Visualizar', 'Vendas.Realizar', 'Vendas.Visualizar',
  'Clientes.Visualizar', 'Clientes.Gerenciar', 'Caixa.Operar',
];

@Component({
  selector: 'app-usuario-dialogo',
  imports: [
    ReactiveFormsModule, MatButtonModule, MatCheckboxModule, MatDialogModule, MatFormFieldModule, MatInputModule,
    MatSelectModule, MatSlideToggleModule,
  ],
  templateUrl: './usuario-dialogo.html',
  styleUrl: './usuario-dialogo.scss',
})
export class UsuarioDialogo {
  private readonly ref = inject(MatDialogRef<UsuarioDialogo, boolean>);
  private readonly servico = inject(UsuariosService);
  private readonly snack = inject(MatSnackBar);
  protected readonly dados = inject<UsuarioDialogoDados>(MAT_DIALOG_DATA);

  protected readonly edicao = !!this.dados.usuario;
  protected readonly grupos = agruparPermissoes(this.dados.catalogo);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly selecionadas = signal(new Set(this.dados.usuario?.permissoes ?? PADRAO_VENDEDOR));

  protected readonly form = inject(FormBuilder).nonNullable.group({
    nomeCompleto: [this.dados.usuario?.nomeCompleto ?? '', [Validators.required, Validators.maxLength(150)]],
    usuario: [
      { value: this.dados.usuario?.usuario ?? '', disabled: this.edicao },
      [Validators.required, Validators.maxLength(100), Validators.pattern(/^[a-zA-Z0-9._\-@]+$/)],
    ],
    email: [this.dados.usuario?.email ?? '', [Validators.email, Validators.maxLength(150)]],
    perfil: [this.dados.usuario?.perfil ?? 'Vendedor', Validators.required],
    comissaoPercentual: [this.dados.usuario?.comissaoPercentual ?? 0, [Validators.required, Validators.min(0), Validators.max(100)]],
    senhaTemporaria: ['', this.edicao ? [] : [Validators.required, senhaForte]],
    ativo: [this.dados.usuario?.ativo ?? true],
  });

  private readonly perfil = toSignal(this.form.controls.perfil.valueChanges, { initialValue: this.form.controls.perfil.value });
  protected readonly ehAdmin = computed(() => this.perfil() === 'Administrador');

  protected marcada(p: string): boolean { return this.ehAdmin() || this.selecionadas().has(p); }

  protected alternar(p: string, marcar: boolean): void {
    const s = new Set(this.selecionadas());
    if (marcar) s.add(p); else s.delete(p);
    this.selecionadas.set(s);
  }

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const v = this.form.getRawValue();
    const permissoes = this.ehAdmin() ? [] : [...this.selecionadas()];
    const email = v.email.trim() || null;

    this.salvando.set(true);
    this.erro.set(null);
    try {
      if (this.dados.usuario) {
        await firstValueFrom(this.servico.atualizar(this.dados.usuario.id, {
          nomeCompleto: v.nomeCompleto, email, perfil: v.perfil, ativo: v.ativo, permissoes,
          comissaoPercentual: Number(v.comissaoPercentual) || 0,
        }));
      } else {
        await firstValueFrom(this.servico.criar({
          nomeCompleto: v.nomeCompleto, usuario: v.usuario, email, perfil: v.perfil,
          senhaTemporaria: v.senhaTemporaria, permissoes, comissaoPercentual: Number(v.comissaoPercentual) || 0,
        }));
      }
      this.snack.open(this.edicao ? 'Usuário atualizado.' : 'Usuário criado. Ele deverá trocar a senha no primeiro acesso.',
        'OK', { duration: 5000 });
      this.ref.close(true);
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }
}
