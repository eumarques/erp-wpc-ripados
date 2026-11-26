import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { AlternarSenha } from '../../../shared/campo-senha';
import { SessaoService } from '../../../core/auth/sessao.service';
import { rotaPendencia } from '../../../core/auth/guards';
import { mensagemErro } from '../../../core/http/erros';

type Etapa = 'senha' | '2fa' | 'recuperacao';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, AlternarSenha],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly sessao = inject(SessaoService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly ano = new Date().getFullYear();
  protected readonly etapa = signal<Etapa>('senha');
  protected readonly carregando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly formSenha = this.fb.group({
    usuario: ['', [Validators.required, Validators.maxLength(100)]],
    senha: ['', [Validators.required, Validators.maxLength(200)]],
  });

  protected readonly formCodigo = this.fb.group({
    codigo: ['', [Validators.required, Validators.maxLength(20)]],
  });

  protected async entrar(): Promise<void> {
    if (this.formSenha.invalid || this.carregando()) return;
    const { usuario, senha } = this.formSenha.getRawValue();
    await this.executar(async () => {
      const r = await this.sessao.login(usuario, senha);
      if (r === 'requer2fa') {
        this.formSenha.controls.senha.reset();
        this.alterarEtapa('2fa');
      } else {
        await this.seguir();
      }
    });
  }

  protected async confirmarCodigo(): Promise<void> {
    if (this.formCodigo.invalid || this.carregando()) return;
    const { codigo } = this.formCodigo.getRawValue();
    await this.executar(async () => {
      if (this.etapa() === 'recuperacao') await this.sessao.loginRecuperacao(codigo);
      else await this.sessao.login2fa(codigo);
      await this.seguir();
    });
  }

  protected alterarEtapa(etapa: Etapa): void {
    this.erro.set(null);
    this.formCodigo.reset();
    this.etapa.set(etapa);
  }

  private async seguir(): Promise<void> {
    const s = this.sessao.sessao();
    await this.router.navigateByUrl(s ? rotaPendencia(s) ?? '/' : '/');
  }

  private async executar(acao: () => Promise<void>): Promise<void> {
    this.carregando.set(true);
    this.erro.set(null);
    try {
      await acao();
    } catch (e) {
      this.erro.set(mensagemErro(e));
      // Sessão de 2FA expirada: recomeça pelo usuário e senha.
      if (this.etapa() !== 'senha' && mensagemErro(e).includes('Entre novamente')) this.alterarEtapa('senha');
    } finally {
      this.carregando.set(false);
    }
  }
}
