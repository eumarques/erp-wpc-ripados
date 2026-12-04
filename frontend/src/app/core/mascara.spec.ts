import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { documentoValido } from './formatacao';
import { Mascara, TipoMascara, mascarar } from './mascara';

@Component({
  imports: [ReactiveFormsModule, FormsModule, Mascara],
  template: `
    <input id="reativo" [formControl]="controle" [appMascara]="tipo()" />
    <input id="modelo" name="m" [ngModel]="valor()" (ngModelChange)="valor.set($event)" appMascara="cep" />
  `,
})
class Tela {
  readonly controle = new FormControl('');
  readonly tipo = signal<TipoMascara>('cpf');
  readonly valor = signal('');
}

describe('diretiva Mascara', () => {
  const digitar = (el: HTMLInputElement, texto: string) => {
    el.focus();
    el.value = texto;
    el.dispatchEvent(new Event('input'));
  };

  it('formata e entrega o valor formatado ao formulário (reativo e ngModel)', async () => {
    const f = TestBed.createComponent(Tela);
    f.detectChanges();
    await f.whenStable();
    const reativo = f.nativeElement.querySelector('#reativo') as HTMLInputElement;
    const modelo = f.nativeElement.querySelector('#modelo') as HTMLInputElement;

    digitar(reativo, '12345678901');
    expect(reativo.value).toBe('123.456.789-01');
    expect(f.componentInstance.controle.value).toBe('123.456.789-01');

    digitar(modelo, '86071140');
    expect(modelo.value).toBe('86071-140');
    expect(f.componentInstance.valor()).toBe('86071-140');
  });

  it('digitando CPF válido tecla por tecla, o formulário aceita', async () => {
    const f = TestBed.createComponent(Tela);
    f.componentInstance.tipo.set('documento');
    f.componentInstance.controle.setValidators(documentoValido);
    f.detectChanges();
    const el = f.nativeElement.querySelector('#reativo') as HTMLInputElement;
    el.focus();
    for (const ch of '52998224725') {
      el.value += ch; // navegador: caractere no fim, cursor no fim
      el.setSelectionRange(el.value.length, el.value.length);
      el.dispatchEvent(new Event('input'));
    }
    expect(el.value).toBe('529.982.247-25');
    expect(f.componentInstance.controle.value).toBe('529.982.247-25');
    expect(f.componentInstance.controle.errors).toBeNull();
  });

  it('trocar o tipo reformata o que já foi digitado', async () => {
    const f = TestBed.createComponent(Tela);
    f.detectChanges();
    const reativo = f.nativeElement.querySelector('#reativo') as HTMLInputElement;
    f.componentInstance.tipo.set('cnpj');
    f.detectChanges();
    digitar(reativo, '12345678901');
    expect(reativo.value).toBe('12.345.678/901');
    f.componentInstance.tipo.set('cpf');
    f.detectChanges();
    await f.whenStable();
    expect(f.componentInstance.controle.value).toBe('123.456.789-01');
  });
});

describe('mascarar', () => {
  it('CEP enquanto digita', () => {
    expect(mascarar('8607', 'cep')).toBe('8607');
    expect(mascarar('86071', 'cep')).toBe('86071');
    expect(mascarar('860711', 'cep')).toBe('86071-1');
    expect(mascarar('86071140999', 'cep')).toBe('86071-140'); // corta excesso
  });

  it('CPF e CNPJ', () => {
    expect(mascarar('123', 'cpf')).toBe('123');
    expect(mascarar('1234', 'cpf')).toBe('123.4');
    expect(mascarar('12345678901', 'cpf')).toBe('123.456.789-01');
    expect(mascarar('69305232000154', 'cnpj')).toBe('69.305.232/0001-54');
    expect(mascarar('693052', 'cnpj')).toBe('69.305.2');
  });

  it('documento escolhe CPF até 11 dígitos e CNPJ acima', () => {
    expect(mascarar('12345678901', 'documento')).toBe('123.456.789-01');
    expect(mascarar('123456789012', 'documento')).toBe('12.345.678/9012');
    expect(mascarar('69.305.232/0001-54', 'documento')).toBe('69.305.232/0001-54'); // colado já formatado
  });

  it('telefone fixo e celular', () => {
    expect(mascarar('4', 'telefone')).toBe('(4');
    expect(mascarar('43', 'telefone')).toBe('(43');
    expect(mascarar('433', 'telefone')).toBe('(43) 3');
    expect(mascarar('4333334444', 'telefone')).toBe('(43) 3333-4444');
    expect(mascarar('43999998888', 'telefone')).toBe('(43) 99999-8888');
    expect(mascarar('', 'telefone')).toBe('');
  });
});
