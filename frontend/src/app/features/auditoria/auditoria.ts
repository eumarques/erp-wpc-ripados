import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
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
import { AuditoriaService, LogAuditoria, formatarJson } from './auditoria.service';

@Component({
  selector: 'app-auditoria',
  providers: [provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'pt-BR' }],
  imports: [
    DatePipe, FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatInputModule,
    MatPaginatorModule, MatProgressBarModule, MatSelectModule, MatTableModule,
  ],
  templateUrl: './auditoria.html',
  styleUrl: './auditoria.scss',
})
export class Auditoria implements OnInit {
  private readonly servico = inject(AuditoriaService);
  private readonly snack = inject(MatSnackBar);

  protected readonly colunas = ['expandir', 'data', 'usuario', 'acao', 'entidade', 'ip'];
  protected readonly itens = signal<LogAuditoria[]>([]);
  protected readonly total = signal(0);
  protected readonly carregando = signal(true);
  protected readonly entidades = signal<string[]>([]);
  protected readonly aberto = signal<number | null>(null);
  protected readonly json = formatarJson;

  protected acao = '';
  protected usuario = '';
  protected entidade: string | null = null;
  protected de: Date | null = null;
  protected ate: Date | null = null;
  protected pagina = 1;
  protected tamanho = 50;

  private readonly busca$ = new Subject<void>();

  constructor() {
    this.busca$.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => this.recarregar(true));
  }

  async ngOnInit(): Promise<void> {
    firstValueFrom(this.servico.entidades()).then(e => this.entidades.set(e)).catch(() => {});
    await this.recarregar();
  }

  protected buscar(): void { this.busca$.next(); }
  protected filtrar(): void { this.recarregar(true); }
  protected alternar(l: LogAuditoria): void { this.aberto.update(id => (id === l.id ? null : l.id)); }
  protected readonly expandido = (_: number, l: LogAuditoria) => this.aberto() === l.id;

  protected paginar(e: PageEvent): void {
    this.pagina = e.pageIndex + 1;
    this.tamanho = e.pageSize;
    this.recarregar();
  }

  private async recarregar(voltarPrimeiraPagina = false): Promise<void> {
    if (voltarPrimeiraPagina) this.pagina = 1;
    this.carregando.set(true);
    this.aberto.set(null);
    try {
      const r = await firstValueFrom(this.servico.listar({
        acao: this.acao, usuario: this.usuario, entidade: this.entidade,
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
