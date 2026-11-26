import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { toDataURL } from 'qrcode';
import { firstValueFrom } from 'rxjs';
import { SessaoService } from '../../../core/auth/sessao.service';
import { rotaPendencia } from '../../../core/auth/guards';
import { mensagemErro } from '../../../core/http/erros';

interface Configuracao2fa { ativo: boolean; chave: string | null; uriAutenticador: string | null; }

@Component({
  selector: 'app-configurar-2fa',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  templateUrl: './configurar-2fa.html',
  styleUrl: './configurar-2fa.scss',
})
export class Configurar2fa implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);
  private readonly clipboard = inject(Clipboard);
  private readonly sessao = inject(SessaoService);

  protected readonly chave = signal<string | null>(null);
  protected readonly qrCode = signal<string | null>(null);
  protected readonly codigosRecuperacao = signal<string[] | null>(null);
  protected readonly carregando = signal(true);
  protected readonly erro = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    codigo: ['', [Validators.required, Validators.pattern(/^\s*\d{3}\s?\d{3}\s*$/)]],
  });

  async ngOnInit(): Promise<void> {
    try {
      const c = await firstValueFrom(this.http.get<Configuracao2fa>('/api/conta/2fa'));
      if (c.ativo) {
        await this.router.navigateByUrl('/');
        return;
      }
      this.chave.set(c.chave);
      if (c.uriAutenticador) this.qrCode.set(await toDataURL(c.uriAutenticador, { margin: 1, width: 220 }));
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  protected async ativar(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.carregando()) return;
    this.carregando.set(true);
    this.erro.set(null);
    try {
      const r = await firstValueFrom(this.http.post<{ codigosRecuperacao: string[] }>(
        '/api/conta/2fa/ativar', this.form.getRawValue()));
      this.codigosRecuperacao.set(r.codigosRecuperacao);
      await this.sessao.carregar();
    } catch (e) {
      this.erro.set(mensagemErro(e));
    } finally {
      this.carregando.set(false);
    }
  }

  protected copiarCodigos(): void {
    this.clipboard.copy((this.codigosRecuperacao() ?? []).join('\n'));
    this.snack.open('Códigos copiados.', 'OK', { duration: 3000 });
  }

  protected async continuar(): Promise<void> {
    const s = this.sessao.sessao();
    await this.router.navigateByUrl(s ? rotaPendencia(s) ?? '/' : '/');
  }

  protected async sair(): Promise<void> {
    await this.sessao.logout();
    await this.router.navigateByUrl('/login');
  }
}
