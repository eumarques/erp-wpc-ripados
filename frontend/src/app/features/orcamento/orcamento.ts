import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { mensagemErro } from '../../core/http/erros';
import { Produto, ProdutosService } from '../produtos/produtos.service';
import { CODIGO_PRESILHA, PRESILHAS_POR_PLACA, calcularOrcamento, textoOrcamento } from './calculo-orcamento';


@Component({
  selector: 'app-orcamento',
  imports: [
    CurrencyPipe, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, MatSlideToggleModule, RouterLink,
  ],
  templateUrl: './orcamento.html',
  styleUrl: './orcamento.scss',
})
export class Orcamento implements OnInit {
  private readonly produtos = inject(ProdutosService);
  private readonly snack = inject(MatSnackBar);
  private readonly clipboard = inject(Clipboard);

  protected readonly presilhasPorPlaca = PRESILHAS_POR_PLACA;

  protected readonly placas = signal<Produto[]>([]);
  /** 'parede': calcula pela largura/altura · 'quantidade': o cliente já sabe quantas placas quer. */
  protected readonly modo = signal<'parede' | 'quantidade'>('parede');
  protected readonly cliente = signal('');
  protected readonly larguraM = signal<number | null>(null);
  protected readonly alturaM = signal<number | null>(null);
  protected readonly quantidadePlacas = signal<number | null>(null);
  protected readonly placaId = signal<string | null>(null);
  protected readonly precoPlaca = signal(69.9);
  protected readonly precoPresilha = signal(1.3);
  protected readonly comPresilhas = signal(true);

  private readonly entrada = computed(() => ({
    cliente: this.cliente(),
    larguraM: Number(this.larguraM()) || 0,
    alturaM: Number(this.alturaM()) || 0,
    quantidadePlacas: this.modo() === 'quantidade' ? Number(this.quantidadePlacas()) || 0 : null,
    precoPlaca: Number(this.precoPlaca()) || 0,
    precoPresilha: Number(this.precoPresilha()) || 0,
    comPresilhas: this.comPresilhas(),
    cor: this.descreverCor(this.placas().find(p => p.id === this.placaId())),
  }));
  protected readonly resultado = computed(() => calcularOrcamento(this.entrada()));
  protected readonly texto = computed(() => {
    const r = this.resultado();
    return r ? textoOrcamento(this.entrada(), r) : '';
  });

  async ngOnInit(): Promise<void> {
    try {
      const r = await firstValueFrom(this.produtos.listar({ ativo: true, tamanho: 100, ordenar: 'Nome' }));
      this.placas.set(r.itens.filter(p => p.sku !== CODIGO_PRESILHA));
      const presilha = r.itens.find(p => p.sku === CODIGO_PRESILHA);
      if (presilha) this.precoPresilha.set(presilha.precoVenda);
      const primeira = this.placas()[0];
      if (primeira) this.precoPlaca.set(primeira.precoVenda);
    } catch (e) {
      this.snack.open(mensagemErro(e), 'OK', { duration: 6000 });
    }
  }

  /** "Branco Polar (1101)" */
  private descreverCor(p: Produto | undefined): string | null {
    return p ? `${p.codigoCor ?? p.nome} (${p.sku})` : null;
  }

  protected escolherPlaca(id: string | null): void {
    this.placaId.set(id);
    const p = this.placas().find(x => x.id === id);
    if (p) this.precoPlaca.set(p.precoVenda);
  }

  protected copiar(): void {
    if (this.clipboard.copy(this.texto())) this.snack.open('Orçamento copiado. É só colar no WhatsApp.', 'OK', { duration: 3000 });
  }

  protected whatsapp(): void {
    window.open(`https://wa.me/?text=${encodeURIComponent(this.texto())}`, '_blank', 'noopener');
  }

  protected limpar(): void {
    this.cliente.set('');
    this.larguraM.set(null);
    this.alturaM.set(null);
    this.quantidadePlacas.set(null);
  }
}
