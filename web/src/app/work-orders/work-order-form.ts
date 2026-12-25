import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { debounceTime, firstValueFrom, map } from 'rxjs';
import { DateField, HALF_DATE } from '../core/date-field';
import { FirstField } from '../core/first-field';
import { Loading } from '../core/loading';
import { Outcome, outcomeOf, problemOf } from '../core/outcome';
import { SaveProblem } from '../core/save-problem';
import { TYPING_PAUSE } from '../core/typing';
import { Customer } from '../customers/customer.model';
import { CustomersApi } from '../customers/customers.api';
import { ChangeProblem } from './change-problem';
import { ListAddress } from '../core/list-address';
import { OrderChanges } from './order-changes';
import { OrderValues, PRIORITIES, Priority, priorityNames, WorkOrder } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

type Field = 'customer' | 'title' | 'appliance' | 'description' | 'dueDate';

const needed: Partial<Record<Field, string>> = {
  customer: 'Choose a customer from the list.',
  title: 'Enter a title.',
  appliance: 'Enter an appliance.',
};

/**
 * Creates an order, or edits the one in the address. The page only checks that the needed fields
 * are filled. The limits are the server's, and its messages show under the fields.
 * An edit goes through OrderChanges like every change of the details page, so it sends the
 * version the form was loaded with.
 */
@Component({
  selector: 'app-work-order-form',
  imports: [
    ChangeProblem,
    DateField,
    FirstField,
    Loading,
    MatAutocompleteModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    ReactiveFormsModule,
    RouterLink,
    SaveProblem,
  ],
  providers: [OrderChanges],
  templateUrl: './work-order-form.html',
  styleUrl: './work-order-form.css',
})
export class WorkOrderForm {
  private readonly api = inject(WorkOrdersApi);
  private readonly customersApi = inject(CustomersApi);
  private readonly router = inject(Router);
  private readonly listAddress = inject(ListAddress);
  protected readonly changes = inject(OrderChanges);

  /** Empty for a new order. */
  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id');

  protected readonly priorities = PRIORITIES;
  protected readonly priorityNames = priorityNames;
  protected readonly orderList = { link: '/work-orders', name: 'work orders' };

  /** The customer field holds the typed text until a customer is picked from the list. */
  protected readonly form = new FormGroup({
    customer: new FormControl<string | Customer>('', {
      nonNullable: true,
      validators: [
        Validators.required,
        (control) => (typeof control.value === 'string' ? { notPicked: true } : null),
      ],
    }),
    title: new FormControl('', { nonNullable: true, validators: Validators.required }),
    appliance: new FormControl('', { nonNullable: true, validators: Validators.required }),
    description: new FormControl('', { nonNullable: true }),
    priority: new FormControl<Priority>('normal', { nonNullable: true }),
    dueDate: new FormControl('', { nonNullable: true }),
  });

  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);
  /** After a Reload the fields the user did not touch have new values. The page says so. */
  protected readonly loadedAgain = signal(false);

  /** Locked is an order that the server does not let this user edit. */
  protected readonly state = computed(() => {
    if (!this.id) {
      return 'ready';
    }
    const state = this.changes.state();
    return state === 'ready' && !this.allows('edit') ? 'locked' : state;
  });

  protected readonly heading = computed(() => {
    if (!this.id) {
      return 'New work order';
    }
    if (this.state() === 'gone') {
      return 'Work order not found';
    }
    const order = this.changes.order();
    return order ? `Edit work order ${order.number}` : 'Edit work order';
  });

  /** The customer of an order that may not get another one. It shows as text. */
  protected readonly fixedCustomer = computed(() => {
    const order = this.changes.order();
    return order && !this.allows('changeCustomer') ? order.customer : null;
  });

  private readonly choice = toSignal(this.form.controls.customer.valueChanges, {
    initialValue: this.form.controls.customer.value,
  });

  /** The list offers no archived customers. The one an order already has may stay. */
  protected readonly archivedChoice = computed(() => {
    const choice = this.choice();
    return typeof choice !== 'string' && choice.isArchived;
  });

  private readonly customerSearch = toSignal(
    this.form.controls.customer.valueChanges.pipe(
      debounceTime(TYPING_PAUSE),
      map((value) => (typeof value === 'string' ? value.trim() : '')),
    ),
    { initialValue: '' },
  );

  protected readonly customers = rxResource({
    params: () => this.customerSearch() || undefined,
    stream: ({ params }) => this.customersApi.search(params, false),
  });

  /** Cancel leaves a new order for the list as the user left it, and an edit for its order. */
  protected readonly cancel = this.id
    ? { link: ['/work-orders', this.id], params: {} }
    : { link: ['/work-orders'], params: this.listAddress.of('workOrders') };

  constructor() {
    if (this.id) {
      void this.changes.load(this.id);
    }

    effect(() => {
      const order = this.changes.order();
      if (order) {
        untracked(() => this.fill(order));
      }
    });
  }

  protected nameOf(choice: string | Customer): string {
    return typeof choice === 'string' ? choice : choice.name;
  }

  protected errorOf(field: Field): string | null {
    const control = this.form.controls[field];
    if (control.hasError('halfDate')) {
      return HALF_DATE;
    }
    return control.getError('server') ?? (control.invalid ? (needed[field] ?? null) : null);
  }

  protected afterReload(): void {
    this.problem.set(null);
    this.loadedAgain.set(true);
  }

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    // Enter saves without leaving the field, so half a date in it is not checked yet.
    this.form.controls.dueDate.updateValueAndValidity();
    const values = this.values();
    if (this.sending() || this.form.invalid || !values) {
      return;
    }

    this.sending.set(true);
    this.problem.set(null);
    this.loadedAgain.set(false);

    const { outcome, saved } = this.id ? await this.update(values) : await this.create(values);
    if (saved) {
      // The button stays off until the page is gone, so a late click can't send again.
      await this.router.navigate(['/work-orders', saved.id]);
      return;
    }

    this.sending.set(false);
    this.problem.set(problemOf(withCustomerField(outcome), this.form));
  }

  private async update(values: OrderValues): Promise<Saved> {
    const outcome = await this.changes.send((order) =>
      this.api.update(order.id, values, order.version),
    );
    return { outcome, saved: outcome.kind === 'ok' ? this.changes.order() : null };
  }

  /** A new order has no OrderChanges to go through, so this is the one place that sends it. */
  private async create(values: OrderValues): Promise<Saved> {
    try {
      const saved = await firstValueFrom(this.api.create(values));
      return { outcome: { kind: 'ok' }, saved };
    } catch (error) {
      return { outcome: outcomeOf(error), saved: null };
    }
  }

  private values(): OrderValues | null {
    const { customer, title, appliance, description, priority, dueDate } = this.form.getRawValue();
    if (typeof customer === 'string') {
      return null;
    }

    return {
      customerId: customer.id,
      title: title.trim(),
      description: description.trim() || null,
      appliance: appliance.trim(),
      priority,
      dueDate: dueDate || null,
    };
  }

  /**
   * Puts the order in the fields the user has not changed. After a Reload the typed text stays
   * and the rest shows what is saved now.
   */
  private fill(order: WorkOrder): void {
    const set = <T>(control: FormControl<T>, value: T) => {
      if (control.pristine) {
        control.setValue(value);
      }
    };

    const controls = this.form.controls;
    if (this.fixedCustomer()) {
      // The field is not on the page then, so a choice made before must not stay in it.
      controls.customer.reset(order.customer);
    } else {
      set(controls.customer, order.customer);
    }
    set(controls.title, order.title);
    set(controls.appliance, order.appliance);
    set(controls.description, order.description ?? '');
    set(controls.priority, order.priority);
    set(controls.dueDate, order.dueDate ?? '');
  }

  private allows(action: string): boolean {
    return (
      this.changes.order()?.allowedActions.some((allowed) => allowed.action === action) ?? false
    );
  }
}

interface Saved {
  outcome: Outcome;
  saved: WorkOrder | null;
}

/** The server names the field customerId. The form calls it customer. */
function withCustomerField(outcome: Outcome): Outcome {
  if (outcome.kind !== 'invalid' || !('customerId' in outcome.fieldErrors)) {
    return outcome;
  }
  const { customerId, ...others } = outcome.fieldErrors;
  return { kind: 'invalid', fieldErrors: { customer: customerId, ...others } };
}
