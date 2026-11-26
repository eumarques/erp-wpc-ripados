import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatChipsModule } from '@angular/material/chips';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import { FormaPagamento, ROTULO_FORMA, StatusVenda, VendaResumo, VendasService } from './vendas.service';
import { VendaDetalheDialogo } from './venda-detalhe-dialogo';

@Component({
  selector: 'app-vendas-lista',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [
    CurrencyPipe, DatePipe, FormsModule, MatButtonModule, MatChipsModule, MatDatepickerModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule,
  ],
  templateUrl: './vendas-lista.html',
  styleUrl: './vendas-lista.scss',
})
export class VendasLista implements OnInit {
  private readonly servico = inject(VendasService);
  private readonly dialogo = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);

  private readonly router = inject(Router);
  /** Vindo de Clientes → "Ver compras" (query params). */
  readonly clienteId = input<string>();
  readonly cliente = input<string>();

  protected readonly colunas = ['numero', 'data', 'cliente', 'vendedor', 'itens', 'formas', 'total', 'status'];
  protected readonly formas = Object.entries(ROTULO_FORMA) as [FormaPagamento, string][];
  protected readonly itens = signal<VendaResumo[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);

  protected numero: number | null = null;
  protected status: StatusVenda | null = null;
  protected forma: FormaPagamento | null = null;
  protected de: Date | null = null;
  protected ate: Date | null = null;
  protected pagina = 1;
  protected tamanho = 25;

  private readonly numero$ = new Subject<void>();

  constructor() {
    this.numero$.pipe(debounceTime(400), takeUntilDestroyed()).subscribe(() => this.recarregar(true));
  }

  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected rotulosFormas(v: VendaResumo): string { return v.formas.map(f => ROTULO_FORMA[f]).join(', '); }
  protected digitouNumero(): void { this.numero$.next(); }
  protected filtrar(): void { this.recarregar(true); }

  protected paginar(e: PageEvent): void {
    this.pagina = e.pageIndex + 1;
    this.tamanho = e.pageSize;
    this.recarregar();
  }

  protected removerFiltroCliente(): void {
    this.router.navigate(['/vendas']).then(() => this.recarregar(true));
  }

  protected abrir(v: VendaResumo): void {
    this.dialogo.open(VendaDetalheDialogo, { data: v.id, width: '720px', maxWidth: '95vw', autoFocus: 'dialog' })
      .afterClosed().subscribe(alterou => { if (alterou) this.recarregar(); });
  }

  private async recarregar(voltarPrimeiraPagina = false): Promise<void> {
    if (voltarPrimeiraPagina) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.listar({
        numero: this.numero || null, status: this.status, forma: this.forma, clienteId: this.clienteId() ?? null,
        de: dataIso(this.de), ate: dataIso(this.ate), pagina: this.pagina, tamanho: this.tamanho,
      }));
      this.itens.set(r.itens);
      this.total.set(r.total);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
