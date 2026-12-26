import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { FirstField } from '../core/first-field';
import { ListAddress } from '../core/list-address';
import { Loading } from '../core/loading';
import { Outcome, outcomeOf, problemOf } from '../core/outcome';
import { SaveProblem } from '../core/save-problem';
import { CustomerValues } from './customer.model';
import { CustomersApi } from './customers.api';

type Field = 'name' | 'phone' | 'email' | 'address';

const needed: Partial<Record<Field, string>> = {
  name: 'Enter a name.',
  phone: 'Enter a phone number.',
};

/**
 * Creates a customer, or edits the one in the address. The page only checks that the name and
 * the phone are filled. The limits are the server's, and its messages show under the fields.
 */
@Component({
  selector: 'app-customer-form',
  imports: [
    FirstField,
    Loading,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
    RouterLink,
    SaveProblem,
  ],
  templateUrl: './customer-form.html',
  styleUrl: './customer-form.css',
})
export class CustomerForm {
  private readonly api = inject(CustomersApi);
  private readonly router = inject(Router);

  /** The way back is the list as the user left it, with its search and page. */
  protected readonly listParams = inject(ListAddress).of('customers');

  /** Empty for a new customer. */
  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id');

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: Validators.required }),
    phone: new FormControl('', { nonNullable: true, validators: Validators.required }),
    email: new FormControl('', { nonNullable: true }),
    address: new FormControl('', { nonNullable: true }),
  });

  protected readonly state = signal<'loading' | 'ready' | 'failed' | 'gone'>(
    this.id ? 'loading' : 'ready',
  );
  protected readonly archived = signal(false);
  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected readonly heading = computed(() => {
    if (!this.id) {
      return 'New customer';
    }
    return this.state() === 'gone' ? 'Customer not found' : 'Edit customer';
  });

  /**
   * A second send could create the customer twice, so the problem names the list to check.
   * An edit can be sent again without harm.
   */
  protected readonly listToCheck = this.id ? null : { link: '/customers', name: 'customers' };

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    if (!this.id) {
      return;
    }

    this.state.set('loading');
    try {
      const customer = await firstValueFrom(this.api.get(this.id));
      this.form.reset({
        name: customer.name,
        phone: customer.phone,
        email: customer.email ?? '',
        address: customer.address ?? '',
      });
      this.archived.set(customer.isArchived);
      this.state.set('ready');
    } catch (error) {
      this.state.set(outcomeOf(error).kind === 'gone' ? 'gone' : 'failed');
    }
  }

  protected errorOf(field: Field): string | null {
    const control = this.form.controls[field];
    return control.getError('server') ?? (control.invalid ? (needed[field] ?? null) : null);
  }

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.sending() || this.form.invalid) {
      return;
    }

    this.sending.set(true);
    this.problem.set(null);

    const outcome = await this.send(this.values());
    if (outcome.kind === 'ok') {
      // The button stays off until the page is gone, so a late click can't send again.
      await this.router.navigate(['/customers'], { queryParams: this.listParams });
      return;
    }

    this.sending.set(false);
    if (outcome.kind === 'gone') {
      this.state.set('gone');
    } else {
      this.problem.set(problemOf(outcome, this.form));
    }
  }

  private async send(values: CustomerValues): Promise<Outcome> {
    try {
      await firstValueFrom(this.id ? this.api.update(this.id, values) : this.api.create(values));
      return { kind: 'ok' };
    } catch (error) {
      return outcomeOf(error);
    }
  }

  private values(): CustomerValues {
    const { name, phone, email, address } = this.form.getRawValue();
    return {
      name: name.trim(),
      phone: phone.trim(),
      email: email.trim() || null,
      address: address.trim() || null,
    };
  }
}
