import { Component, OnInit, inject, input, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { SessaoService } from '../../core/auth/sessao.service';
import { Permissao } from '../../core/auth/permissoes';
import { mensagemErro } from '../../core/http/erros';
import { MotivoDialogo, MotivoDialogoDados } from '../../shared/motivo-dialogo';
import { Conta, FinanceiroService, StatusConta, TipoConta, TotaisContas } from './financeiro.service';
import { NovaContaDialogo, QuitarDialogo } from './conta-dialogos';

/** Contas a pagar ou a receber (o tipo vem dos dados da rota). */
@Component({
  selector: 'app-contas',
  imports: [CurrencyPipe, DatePipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatMenuModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule],
  templateUrl: './contas.html',
  styleUrl: './contas.scss',
})
export class Contas implements OnInit {
  readonly tipo = input.required<TipoConta>();
  private readonly servico = inject(FinanceiroService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly podeGerenciar = inject(SessaoService).pode(Permissao.FinanceiroGerenciar);

  protected readonly colunas = ['vencimento', 'descricao', 'pessoa', 'categoria', 'valor', 'status', 'acoes'];
  protected readonly itens = signal<Conta[]>([]);
  protected readonly total = signal(0);
  protected readonly totais = signal<TotaisContas | null>(null);
  protected readonly carregando = signal(true);

  protected status: StatusConta | null = 'Aberta';
  protected busca = '';
  protected somenteVencidas = false;
  protected pagina = 1;
  protected tamanho = 25;
  private readonly busca$ = new Subject<void>();

  constructor() { this.busca$.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => this.recarregar(true)); }
  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected get pagar(): boolean { return this.tipo() === 'pagar'; }
  protected buscar(): void { this.busca$.next(); }
  protected paginar(e: PageEvent): void { this.pagina = e.pageIndex + 1; this.tamanho = e.pageSize; this.recarregar(); }

  protected nova(): void {
    this.dialogo.open(NovaContaDialogo, { data: { modo: 'conta', tipo: this.tipo() }, width: '620px', maxWidth: '95vw' })
      .afterClosed().subscribe(ok => { if (ok) { this.snack.open('Conta registrada.', 'OK', { duration: 3000 }); this.recarregar(); } });
  }

  protected quitar(c: Conta): void {
    this.dialogo.open(QuitarDialogo, { data: { tipo: this.tipo(), conta: c }, width: '560px', maxWidth: '95vw' })
      .afterClosed().subscribe(ok => { if (ok) { this.snack.open(this.pagar ? 'Pagamento registrado.' : 'Recebimento registrado.', 'OK', { duration: 3000 }); this.recarregar(); } });
  }

  protected estornar(c: Conta): void { this.motivo(c, 'Estornar ' + (this.pagar ? 'pagamento' : 'recebimento'), 'estornar'); }
  protected cancelar(c: Conta): void { this.motivo(c, 'Cancelar conta', 'cancelar'); }

  private motivo(c: Conta, titulo: string, acao: 'estornar' | 'cancelar'): void {
    const valor = c.valor.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' });
    const dados: MotivoDialogoDados = {
      titulo, perigo: true, confirmar: acao === 'estornar' ? 'Estornar' : 'Cancelar conta',
      mensagem: `${c.descricao} — ${valor}. ` + (acao === 'estornar'
        ? 'A conta volta para "em aberto" e é gerado o lançamento inverso no fluxo de caixa.'
        : 'A conta deixa de ser cobrada.'),
    };
    this.dialogo.open(MotivoDialogo, { data: dados, maxWidth: '95vw' }).afterClosed().subscribe(async (motivo?: string) => {
      if (!motivo) return;
      try {
        await firstValueFrom(acao === 'estornar' ? this.servico.estornar(this.tipo(), c.id, motivo) : this.servico.cancelarConta(this.tipo(), c.id, motivo));
        this.snack.open(acao === 'estornar' ? 'Estorno registrado.' : 'Conta cancelada.', 'OK', { duration: 3000 });
        await this.recarregar();
      } catch (e) {
        this.snack.open(mensagemErro(e), 'OK', { duration: 7000 });
      }
    });
  }

  protected async recarregar(primeira = false): Promise<void> {
    if (primeira) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.contas(this.tipo(), {
        status: this.status, busca: this.busca, somenteVencidas: this.somenteVencidas, pagina: this.pagina, tamanho: this.tamanho,
      }));
      this.itens.set(r.pagina.itens);
      this.total.set(r.pagina.total);
      this.totais.set(r.totais);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
