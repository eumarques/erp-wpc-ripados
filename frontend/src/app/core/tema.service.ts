import { Injectable, signal } from '@angular/core';

export type Tema = 'sistema' | 'claro' | 'escuro';
const CHAVE = 'wpc.tema';

/** Preferência de tema por navegador (conveniência local; não é dado de negócio). */
@Injectable({ providedIn: 'root' })
export class TemaService {
  readonly tema = signal<Tema>(this.ler());

  constructor() { this.aplicar(this.tema()); }

  definir(tema: Tema): void {
    this.tema.set(tema);
    this.aplicar(tema);
    try { localStorage.setItem(CHAVE, tema); } catch { /* armazenamento indisponível */ }
  }

  private aplicar(tema: Tema): void {
    const raiz = document.documentElement;
    if (tema === 'sistema') raiz.removeAttribute('data-tema');
    else raiz.setAttribute('data-tema', tema);
  }

  private ler(): Tema {
    try {
      const v = localStorage.getItem(CHAVE);
      return v === 'claro' || v === 'escuro' ? v : 'sistema';
    } catch {
      return 'sistema';
    }
  }
}
