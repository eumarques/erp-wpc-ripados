import { Component, inject } from '@angular/core';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';

/** Mensagem para o cliente preencher os dados de cadastro/entrega e devolver no WhatsApp. */
export const TEXTO_DADOS_CLIENTE = [
  'Olá! 😊 Para fazermos o seu cadastro e calcularmos o frete, por favor preencha os dados abaixo e nos envie:', '',
  '👤 Nome / Razão Social: ',
  '🪪 CPF / CNPJ: ',
  '🧾 Inscrição Estadual (só empresa, ou ISENTO): ',
  '📞 Telefone: ',
  '📧 E-mail: ',
  '📮 CEP: ',
  '📍 Rua: ',
  '🔢 Número: ',
  '🏢 Complemento: ',
  '🏘️ Bairro: ',
  '🏙️ Cidade / UF: ', '',
  'Obrigado! 🙏',
].join('\n');

/** Botão que copia o pedido de dados para enviar ao cliente no WhatsApp. */
@Component({
  selector: 'app-pedir-dados-cliente',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <button mat-stroked-button type="button" (click)="copiar()">
      <mat-icon>contact_page</mat-icon> Pedir dados do cliente
    </button>
  `,
})
export class PedirDadosCliente {
  private readonly clipboard = inject(Clipboard);
  private readonly snack = inject(MatSnackBar);

  protected copiar(): void {
    if (this.clipboard.copy(TEXTO_DADOS_CLIENTE))
      this.snack.open('Mensagem copiada. Cole no WhatsApp do cliente.', 'OK', { duration: 3000 });
  }
}
