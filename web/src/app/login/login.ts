import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router } from '@angular/router';
import { ApiError, apiErrorOf } from '../core/api-error';
import { safeReturnUrl } from '../core/return-url';
import { Session } from '../core/session';
import { Entry } from '../layout/entry';

type Field = 'email' | 'password';

@Component({
  selector: 'app-login',
  imports: [Entry, ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly session = inject(Session);

  protected readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: Validators.required }),
    password: new FormControl('', { nonNullable: true, validators: Validators.required }),
  });
  protected readonly sending = signal(false);
  protected readonly message = signal<string | null>(null);

  protected async submit(): Promise<void> {
    if (this.sending() || this.form.invalid) {
      return;
    }

    this.sending.set(true);
    this.message.set(null);
    const { email, password } = this.form.getRawValue();

    try {
      await this.session.login(email, password);
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
      await this.router.navigateByUrl(safeReturnUrl(returnUrl));
    } catch (error) {
      this.show(apiErrorOf(error));
    } finally {
      this.sending.set(false);
    }
  }

  protected errorOf(field: Field): string | null {
    const control = this.form.controls[field];
    if (control.hasError('required')) {
      return field === 'email' ? 'Enter your email.' : 'Enter your password.';
    }

    return control.getError('server') ?? null;
  }

  private show(error: ApiError): void {
    const fields = (['email', 'password'] as const).filter((field) => error.fieldErrors[field]);

    // A server message on a field goes away with the next key, because the validators run again.
    for (const field of fields) {
      this.form.controls[field].setErrors({ server: error.fieldErrors[field].join(' ') });
    }

    if (fields.length > 0) {
      return;
    }

    if (error.status === 401) {
      this.message.set('The email or the password is wrong.');
    } else if (error.status === 429) {
      const wait = error.retryAfterSeconds ? `${error.retryAfterSeconds} seconds` : 'a minute';
      this.message.set(`Too many attempts. Wait ${wait} and try again.`);
    } else {
      this.message.set('The login did not work. Try again in a moment.');
    }
  }
}
