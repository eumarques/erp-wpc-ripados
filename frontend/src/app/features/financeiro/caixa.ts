import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { ValorDialogo, ValorDialogoDados, ValorDialogoResultado } from '../../shared/valor-dialogo';
import { FinanceiroService, ResumoCaixa } from './financeiro.service';

@Component({
  selector: 'app-caixa',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './caixa.html',
  styleUrl: './caixa.scss',
})
export class CaixaPagina implements OnInit {
  private readonly servico = inject(FinanceiroService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);

  protected readonly atual = signal<ResumoCaixa | null>(null);
  protected readonly historico = signal<ResumoCaixa[]>([]);
  protected readonly carregando = signal(true);

  async ngOnInit(): Promise<void> { await this.carregar(); }

  protected abrir(): void {
    this.perguntar({ titulo: 'Abrir caixa', rotuloValor: 'Dinheiro na gaveta (troco inicial)', valorInicial: 0, minimo: 0,
      rotuloTexto: 'Observação (opcional)', confirmar: 'Abrir caixa' },
    r => this.servico.abrirCaixa(r.valor, r.texto), 'Caixa aberto.');
  }

  protected suprimento(): void {
    this.perguntar({ titulo: 'Suprimento', rotuloValor: 'Valor colocado na gaveta', minimo: 0.01, rotuloTexto: 'Motivo',
      textoObrigatorio: true, ajuda: 'Ex.: troco trazido do banco.' },
    r => this.servico.movimentarCaixa('suprimento', r.valor, r.texto!), 'Suprimento registrado.');
  }

  protected sangria(): void {
    this.perguntar({ titulo: 'Sangria', rotuloValor: 'Valor retirado da gaveta', minimo: 0.01, rotuloTexto: 'Motivo',
      textoObrigatorio: true, ajuda: 'Ex.: depósito bancário, cofre.' },
    r => this.servico.movimentarCaixa('sangria', r.valor, r.texto!), 'Sangria registrada.');
  }

  protected fechar(): void {
    const c = this.atual();
    if (!c) return;
    this.perguntar({ titulo: 'Fechar caixa', rotuloValor: 'Dinheiro contado na gaveta', minimo: 0, confirmar: 'Fechar caixa',
      referencia: { rotulo: 'Valor esperado', valor: c.saldoEsperado }, rotuloTexto: 'Observação',
      ajuda: 'Conte as cédulas e moedas antes de informar.' },
    r => this.servico.fecharCaixa(r.valor, r.texto), 'Caixa fechado.');
  }

  private perguntar(dados: ValorDialogoDados, acao: (r: ValorDialogoResultado) => ReturnType<FinanceiroService['abrirCaixa']>, sucesso: string): void {
    this.dialogo.open(ValorDialogo, { data: dados, maxWidth: '95vw' }).afterClosed().subscribe(async (r?: ValorDialogoResultado) => {
      if (!r) return;
      try {
        await firstValueFrom(acao(r));
        this.snack.open(sucesso, 'OK', { duration: 4000 });
        await this.carregar();
      } catch (e) {
        this.snack.open(mensagemErro(e), 'OK', { duration: 7000 });
      }
    });
  }

  private async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      const [atual, hist] = await Promise.all([
        firstValueFrom(this.servico.caixaAtual()), firstValueFrom(this.servico.historicoCaixa(1, 10)),
      ]);
      this.atual.set(atual);
      this.historico.set(hist.itens.filter(h => h.status === 'Fechado'));
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
