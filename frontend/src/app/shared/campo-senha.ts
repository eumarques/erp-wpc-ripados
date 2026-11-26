import { Component, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

/**
 * Botão "mostrar/ocultar senha" para usar como matSuffix:
 * `<app-alternar-senha matSuffix [campo]="input" />`.
 */
@Component({
  selector: 'app-alternar-senha',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <button mat-icon-button type="button" (click)="alternar()"
            [attr.aria-label]="visivel() ? 'Ocultar senha' : 'Mostrar senha'" [attr.aria-pressed]="visivel()">
      <mat-icon>{{ visivel() ? 'visibility_off' : 'visibility' }}</mat-icon>
    </button>
  `,
})
export class AlternarSenha {
  readonly campo = input.required<HTMLInputElement>();
  protected readonly visivel = signal(false);

  protected alternar(): void {
    this.visivel.update(v => !v);
    this.campo().type = this.visivel() ? 'text' : 'password';
  }
}
