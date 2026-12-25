import { Component } from '@angular/core';
import { Logo } from './logo';

/**
 * The frame of the pages in front of the login. A wide window has two halves: a dark one with
 * the logo and one sentence about the app, and one with the content. A phone shows the logo
 * and the content.
 */
@Component({
  selector: 'app-entry',
  imports: [Logo],
  template: `
    <div class="about">
      <app-logo />
      <p>Plan repair jobs, carry them out and keep track of every order.</p>
    </div>
    <main>
      <div class="surface"><ng-content /></div>
    </main>
  `,
  styleUrl: './entry.css',
})
export class Entry {}
