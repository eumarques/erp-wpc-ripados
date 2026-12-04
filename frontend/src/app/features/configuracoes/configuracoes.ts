import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { Mascara } from '../../core/mascara';
import { TaxaCartao } from '../vendas/vendas.service';

interface Configuracao { chave: string; valor: string; descricao: string; tipo: 'Percentual' | 'Inteiro' | 'Texto'; }

interface LinhaTaxa { forma: 'Debito' | 'Credito'; parcelas: number; percentual: number | null; }

/** Rótulo curto e ordem de exibição; a descrição completa vem do backend e aparece como ajuda. */
const CAMPOS: Record<string, { rotulo: string; ordem: number }> = {
  'Empresa.Nome': { rotulo: 'Nome da empresa', ordem: 1 },
  'Empresa.Documento': { rotulo: 'CNPJ', ordem: 2 },
  'Vendas.DescontoPixPercentual': { rotulo: 'Desconto PIX', ordem: 3 },
  'Vendas.DescontoMaximoVendedorPercentual': { rotulo: 'Desconto máximo do vendedor', ordem: 4 },
  'Vendas.MaximoParcelasCredito': { rotulo: 'Máximo de parcelas no crédito', ordem: 5 },
};

@Component({
  selector: 'app-configuracoes',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, Mascara],
  templateUrl: './configuracoes.html',
  styleUrl: './configuracoes.scss',
})
export class Configuracoes implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly snack = inject(MatSnackBar);

  protected readonly configuracoes = signal<Configuracao[]>([]);
  protected readonly taxas = signal<LinhaTaxa[]>([]);
  protected readonly carregando = signal(true);
  protected readonly salvando = signal(false);
  private originais = new Map<string, string>();

  async ngOnInit(): Promise<void> { await this.carregar(); }

  protected rotulo(c: Configuracao): string { return CAMPOS[c.chave]?.rotulo ?? c.descricao; }

  protected async salvarParametros(): Promise<void> {
    const alteradas = this.configuracoes().filter(c => this.originais.get(c.chave) !== String(c.valor ?? ''));
    if (alteradas.length === 0) {
      this.snack.open('Nenhuma alteração.', 'OK', { duration: 3000 });
      return;
    }
    this.salvando.set(true);
    try {
      for (const c of alteradas)
        await firstValueFrom(this.http.put(`/api/configuracoes/${encodeURIComponent(c.chave)}`, { valor: String(c.valor ?? '') }));
      this.snack.open('Parâmetros salvos.', 'OK', { duration: 4000 });
      await this.carregar();
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 8000 });
    } finally {
      this.salvando.set(false);
    }
  }

  protected async salvarTaxas(): Promise<void> {
    const taxas = this.taxas()
      .filter(t => t.percentual !== null && t.percentual !== undefined && String(t.percentual) !== '')
      .map(t => ({ forma: t.forma, parcelas: t.parcelas, percentual: Number(t.percentual) }));
    this.salvando.set(true);
    try {
      await firstValueFrom(this.http.put('/api/configuracoes/taxas-cartao', { taxas }));
      this.snack.open('Taxas da maquininha salvas.', 'OK', { duration: 4000 });
      await this.carregar();
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 8000 });
    } finally {
      this.salvando.set(false);
    }
  }

  private async carregar(): Promise<void> {
    this.carregando.set(true);
    try {
      const [configs, taxas] = await Promise.all([
        firstValueFrom(this.http.get<Configuracao[]>('/api/configuracoes')),
        firstValueFrom(this.http.get<TaxaCartao[]>('/api/configuracoes/taxas-cartao')),
      ]);
      this.originais = new Map(configs.map(c => [c.chave, c.valor]));
      this.configuracoes.set([...configs].sort((a, b) => (CAMPOS[a.chave]?.ordem ?? 99) - (CAMPOS[b.chave]?.ordem ?? 99)));

      const maxParcelas = Number(configs.find(c => c.chave === 'Vendas.MaximoParcelasCredito')?.valor ?? 12);
      const valor = (forma: string, parcelas: number) =>
        taxas.find(t => t.forma === forma && t.parcelas === parcelas)?.percentual ?? null;
      this.taxas.set([
        { forma: 'Debito', parcelas: 1, percentual: valor('Debito', 1) },
        ...Array.from({ length: maxParcelas }, (_, i) =>
          ({ forma: 'Credito' as const, parcelas: i + 1, percentual: valor('Credito', i + 1) })),
      ]);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 8000 });
    } finally {
      this.carregando.set(false);
    }
  }
}
