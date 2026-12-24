import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <h1>Page not found</h1>
    <p>Nothing is at this address.</p>
    <a routerLink="/work-orders">Go to the work orders</a>
  `,
})
export class NotFound {}
