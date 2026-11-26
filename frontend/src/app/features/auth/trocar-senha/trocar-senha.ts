import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../../core/auth/sessao.service';
import { rotaPendencia } from '../../../core/auth/guards';
import { mensagemErro } from '../../../core/http/erros';
import { camposIguais, senhaForte } from '../../../core/validadores';
import { AlternarSenha } from '../../../shared/campo-senha';

/** Usada tanto na troca obrigatória (tela cheia) quanto em "Alterar senha" dentro do sistema. */
@Component({
  selector: 'app-trocar-senha',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, AlternarSenha],
  templateUrl: './trocar-senha.html',
  styleUrl: './trocar-senha.scss',
  host: { '[class.obrigatoria]': 'obrigatoria()' },
})
export class TrocarSenha {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);
  private readonly sessao = inject(SessaoService);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly obrigatoria = computed(() => !!this.sessao.sessao()?.exigeTrocarSenha);
  protected readonly salvando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly form = this.fb.group(
    {
      senhaAtual: ['', Validators.required],
      novaSenha: ['', [Validators.required, senhaForte]],
      confirmacao: ['', Validators.required],
    },
    { validators: camposIguais('novaSenha', 'confirmacao') },
  );

  protected async salvar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.salvando()) return;
    const { senhaAtual, novaSenha } = this.form.getRawValue();
    this.salvando.set(true);
    this.erro.set(null);
    try {
      await firstValueFrom(this.http.post('/api/conta/alterar-senha', { senhaAtual, novaSenha }));
      const s = await this.sessao.carregar();
      this.snack.open('Senha alterada com sucesso.', 'OK', { duration: 4000 });
      await this.router.navigateByUrl(rotaPendencia(s) ?? '/');
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.salvando.set(false);
    }
  }

  protected async sair(): Promise<void> {
    await this.sessao.logout();
    await this.router.navigateByUrl('/login');
  }
}
