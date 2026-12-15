import { Component } from '@angular/core';

@Component({
  selector: 'app-home',
  template: `
    <h1>Início</h1>
    <p>Ainda não há nada aqui.</p>
  `,
  styles: `
    h1 {
      margin: 0 0 8px;
      font: var(--mat-sys-headline-medium);
    }

    p {
      margin: 0;
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class Home {}
