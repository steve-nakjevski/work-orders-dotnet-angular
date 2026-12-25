import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router, RouterOutlet } from '@angular/router';
import { safeReturnUrl } from './core/return-url';
import { Session } from './core/session';
import { Entry } from './layout/entry';

@Component({
  imports: [Entry, MatButtonModule, RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  private readonly router = inject(Router);
  protected readonly session = inject(Session);

  protected async retry(): Promise<void> {
    await this.session.start();

    // The first try found no user, so the guard opened the login page and kept the address.
    if (this.session.user()) {
      const returnUrl = this.router.parseUrl(this.router.url).queryParamMap.get('returnUrl');
      await this.router.navigateByUrl(safeReturnUrl(returnUrl));
    }
  }
}
