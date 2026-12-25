import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router } from '@angular/router';
import { safeReturnUrl } from '../app/core/return-url';
import { Session } from '../app/core/session';

/** The login page of the demo. Two buttons take the place of the email and the password. */
@Component({
  selector: 'app-login',
  imports: [MatButtonModule],
  template: `
    <main class="login">
      <div class="surface">
        <p class="app-name">Repair Shop</p>
        <h1>Try the demo</h1>
        <p>
          A manager plans the work and sees everything. A technician sees only the orders assigned
          to them. Log out to change the role.
        </p>

        <button
          matButton="filled"
          type="button"
          [disabled]="sending()"
          (click)="enter('manager@example.com')"
        >
          Enter as manager
        </button>
        <button
          matButton="outlined"
          type="button"
          [disabled]="sending()"
          (click)="enter('technician@example.com')"
        >
          Enter as technician
        </button>
      </div>
    </main>
  `,
  styleUrl: '../app/login/login.css',
  styles: `
    .surface {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }

    .surface > * {
      margin: 0;
    }
  `,
})
export class Login {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly session = inject(Session);
  protected readonly sending = signal(false);

  protected async enter(email: string): Promise<void> {
    this.sending.set(true);
    await this.session.login(email, '');
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    await this.router.navigateByUrl(safeReturnUrl(returnUrl));
    this.sending.set(false);
  }
}
