import { Component, OnInit, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DATE_LOCALE } from '@angular/material/core';
import { dataIso } from '../../core/http/pagina';
import { mensagemErro } from '../../core/http/erros';
import {
  Movimentacao, OrigemMovimentacao, ProdutosService, ROTULO_ORIGEM, TipoMovimentacao,
} from '../produtos/produtos.service';

@Component({
  selector: 'app-movimentacoes',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [
    DatePipe, DecimalPipe, FormsModule, MatButtonModule, MatChipsModule, MatDatepickerModule, MatFormFieldModule,
    MatIconModule, MatInputModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule, MatTooltipModule,
  ],
  templateUrl: './movimentacoes.html',
  styleUrl: './movimentacoes.scss',
})
export class Movimentacoes implements OnInit {
  private readonly servico = inject(ProdutosService);
  private readonly snack = inject(MatSnackBar);
  private readonly router = inject(Router);

  /** Vindo de Produtos → "Movimentações" (query params). */
  readonly produtoId = input<string>();
  readonly produto = input<string>();

  protected readonly colunas = ['data', 'codigo', 'cor', 'tipo', 'origem', 'quantidade', 'saldo', 'usuario', 'justificativa'];
  protected readonly origens = Object.entries(ROTULO_ORIGEM) as [OrigemMovimentacao, string][];
  protected rotulo(m: Movimentacao): string { return ROTULO_ORIGEM[m.origem]; }
  protected readonly itens = signal<Movimentacao[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);

  protected busca = '';
  protected tipo: TipoMovimentacao | null = null;
  protected origem: OrigemMovimentacao | null = null;
  protected de: Date | null = null;
  protected ate: Date | null = null;
  protected pagina = 1;
  protected tamanho = 25;

  private readonly busca$ = new Subject<void>();

  constructor() {
    this.busca$.pipe(debounceTime(200), takeUntilDestroyed()).subscribe(() => this.recarregar(true));
  }

  async ngOnInit(): Promise<void> { await this.recarregar(); }

  protected buscar(): void { this.busca$.next(); }
  protected filtrar(): void { this.recarregar(true); }

  protected paginar(e: PageEvent): void {
    this.pagina = e.pageIndex + 1;
    this.tamanho = e.pageSize;
    this.recarregar();
  }

  protected removerFiltroProduto(): void {
    this.router.navigate(['/estoque']).then(() => this.recarregar(true));
  }

  private async recarregar(voltarPrimeiraPagina = false): Promise<void> {
    if (voltarPrimeiraPagina) this.pagina = 1;
    this.carregando.set(true);
    try {
      const r = await firstValueFrom(this.servico.movimentacoes({
        produtoId: this.produtoId() ?? null, busca: this.busca, tipo: this.tipo, origem: this.origem,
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
