import { Component } from '@angular/core';

/** The mark and the name of the app. The name takes the text color of the place it is in. */
@Component({
  selector: 'app-logo',
  template: `
    <img src="logo.svg" alt="" width="28" height="28" />
    <span class="app-name">Repair Shop</span>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: var(--space-3);
      font: var(--type-h2);
      letter-spacing: -0.01em;
      white-space: nowrap;
    }

    img {
      display: block;
      width: var(--logo-size, 28px);
      height: var(--logo-size, 28px);
    }
  `,
})
export class Logo {}
