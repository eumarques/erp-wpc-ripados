import { Mascara } from '../../core/mascara';
import { Component, ElementRef, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule, NgModel } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { PedirDadosCliente } from '../../shared/pedir-dados-cliente';
import { DadosFrete, FRETE_PADRAO, calcularCarga, textoFrete } from './calculo-frete';

@Component({
  selector: 'app-frete',
  imports: [FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule, PedirDadosCliente, Mascara],
  templateUrl: './frete.html',
  styleUrl: '../orcamento/orcamento.scss',
})
export class Frete implements OnInit {
  private readonly rota = inject(ActivatedRoute);
  private readonly snack = inject(MatSnackBar);
  private readonly clipboard = inject(Clipboard);

  protected readonly dados = signal<DadosFrete>({ ...FRETE_PADRAO });
  protected readonly texto = computed(() => textoFrete(this.dados()));
  private readonly campoCidade = viewChild<ElementRef<HTMLInputElement>>('campoCidade');
  private readonly cidadeModel = viewChild('campoCidade', { read: NgModel });

  ngOnInit(): void {
    // Vindo do Orçamento: ?valor=1051.40&pecas=14 preenche valor da nota, peças, volumes e peso.
    const q = this.rota.snapshot.queryParamMap;
    const valor = Number(q.get('valor'));
    if (valor > 0) this.alterar({ valorNota: valor });
    const pecas = Number(q.get('pecas'));
    if (pecas > 0) this.alterarPecas(pecas);
  }

  /** Quantidade de peças recalcula volumes e peso (os dois continuam editáveis). */
  protected alterarPecas(pecas: number | null): void {
    const carga = calcularCarga(Number(pecas));
    this.alterar({ quantidadePecas: pecas, ...(carga ?? {}) });
  }

  protected alterar(parcial: Partial<DadosFrete>): void {
    this.dados.update(d => ({ ...d, ...parcial }));
  }

  /** Cidade destino é obrigatória: sem ela, destaca o campo e não copia/envia. */
  private validar(): boolean {
    if (this.dados().cidadeDestino.trim()) return true;
    this.cidadeModel()?.control.markAsTouched();
    this.campoCidade()?.nativeElement.focus();
    this.snack.open('Informe a cidade destino.', 'OK', { duration: 4000 });
    return false;
  }

  protected copiar(): void {
    if (!this.validar()) return;
    if (this.clipboard.copy(this.texto())) this.snack.open('Dados copiados. É só colar no WhatsApp.', 'OK', { duration: 3000 });
  }

  protected whatsapp(): void {
    if (!this.validar()) return;
    window.open(`https://wa.me/?text=${encodeURIComponent(this.texto())}`, '_blank', 'noopener');
  }

  protected limpar(): void {
    this.dados.set({ ...FRETE_PADRAO });
  }
}
