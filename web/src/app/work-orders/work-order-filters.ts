import {
  Component,
  computed,
  effect,
  ElementRef,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidatorFn,
} from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';
import { DateField, HALF_DATE } from '../core/date-field';
import { Icon } from '../core/icon';
import { SEARCH_MAX } from '../core/paging';
import { Session } from '../core/session';
import { TYPING_PAUSE } from '../core/typing';
import { Customer } from '../customers/customer.model';
import { CustomersApi } from '../customers/customers.api';
import { countActive, isDay, ListFilters, noFilters } from './list-filters';
import {
  PRIORITIES,
  Priority,
  priorityNames,
  statusNames,
  STATUSES,
  Technician,
  WorkOrderListItem,
  WorkOrderStatus,
} from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

const dayOrEmpty: ValidatorFn = (control) => {
  const text = control.value as string;
  return text === '' || isDay(text) ? null : { day: true };
};

/**
 * The controls above the list. They show the filters of the address and report each change.
 * They keep no filter of their own, so the Back button and a link set them like a click does.
 */
@Component({
  selector: 'app-work-order-filters',
  imports: [
    DateField,
    Icon,
    MatAutocompleteModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    ReactiveFormsModule,
  ],
  templateUrl: './work-order-filters.html',
  styleUrl: './work-order-filters.css',
  providers: [
    // A row of filters has no room for an empty line under every field.
    {
      provide: MAT_FORM_FIELD_DEFAULT_OPTIONS,
      useValue: { appearance: 'outline', subscriptSizing: 'dynamic' },
    },
  ],
})
export class WorkOrderFilters {
  private readonly api = inject(WorkOrdersApi);
  private readonly customersApi = inject(CustomersApi);
  private readonly session = inject(Session);
  private readonly builder = inject(NonNullableFormBuilder);

  readonly filters = input.required<ListFilters>();
  /** The orders on the screen. They give a name to a customer or technician the address only has an id for. */
  readonly rows = input<WorkOrderListItem[]>([]);
  readonly changed = output<Partial<ListFilters>>();

  protected readonly statuses = STATUSES;
  protected readonly statusNames = statusNames;
  protected readonly priorities = PRIORITIES;
  protected readonly priorityNames = priorityNames;
  protected readonly searchMax = SEARCH_MAX;
  /** Each from field with its to field. The two stay next to each other when the row wraps. */
  protected readonly dateRanges = [
    [
      { name: 'createdFrom', label: 'Created from' },
      { name: 'createdTo', label: 'Created to' },
    ],
    [
      { name: 'completedFrom', label: 'Completed from' },
      { name: 'completedTo', label: 'Completed to' },
    ],
    [
      { name: 'dueFrom', label: 'Due from' },
      { name: 'dueTo', label: 'Due to' },
    ],
  ] as const;
  private readonly dates = this.dateRanges.flat();

  protected readonly form = this.builder.group({
    status: this.builder.control<WorkOrderStatus[]>([]),
    priority: this.builder.control<Priority | null>(null),
    technicianId: this.builder.control<string | null>(null),
    overdue: false,
    createdFrom: ['', dayOrEmpty],
    createdTo: ['', dayOrEmpty],
    completedFrom: ['', dayOrEmpty],
    completedTo: ['', dayOrEmpty],
    dueFrom: ['', dayOrEmpty],
    dueTo: ['', dayOrEmpty],
  });
  protected readonly search = this.builder.control('');
  protected readonly customerText = new FormControl<string | Customer>('', { nonNullable: true });

  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly noneActive = computed(() => countActive(this.filters()) === 0);

  /** Only a manager may ask for the technicians, so a technician's page sends no request. */
  protected readonly technicians = rxResource({
    params: () => (this.isManager() ? true : undefined),
    stream: () => this.api.technicians(),
  });

  /** A link can name a technician who is not active any more. The select still has to show the filter. */
  protected readonly technicianChoices = computed<Technician[]>(() => {
    const active = this.technicians.hasValue() ? this.technicians.value() : [];
    const id = this.filters().technicianId;
    if (id === null || active.some((technician) => technician.id === id)) {
      return active;
    }

    const row = this.rows().find((order) => order.technicianId === id);
    return [...active, { id, displayName: row?.technicianName ?? 'Technician not in the list' }];
  });

  private readonly customerSearch = toSignal(
    this.customerText.valueChanges.pipe(
      debounceTime(TYPING_PAUSE),
      map((value) => (typeof value === 'string' ? value.trim() : '')),
    ),
    { initialValue: '' },
  );

  protected readonly customers = rxResource({
    params: () => this.customerSearch() || undefined,
    stream: ({ params }) => this.customersApi.search(params, true),
  });

  private readonly picked = signal<Customer | null>(null);

  /**
   * A link can carry the customer's id alone, and the list may be empty. A manager may look the
   * customer up. A technician may not, so their page sends no request.
   */
  private readonly linked = rxResource({
    params: () => {
      const id = this.filters().customerId;
      return this.isManager() && id !== null && this.picked()?.id !== id ? id : undefined;
    },
    stream: ({ params }) => this.customersApi.get(params),
  });

  /** The dates are used less, so they stay folded away until one is set. They never fold by themselves. */
  protected readonly moreOpen = linkedSignal<boolean, boolean>({
    source: () => this.dates.some((date) => this.filters()[date.name] !== ''),
    computation: (hasDate, previous) => hasDate || (previous?.value ?? false),
  });

  private readonly searchBox = viewChild.required('searchBox', { read: ElementRef });
  private readonly customerBox = viewChild('customerBox', { read: ElementRef });
  private readonly removeButton = viewChild('removeButton', { read: ElementRef });
  private focusFollowsCustomer = false;

  /**
   * The customer filter as text: the choice just made, the customer a manager's page looked up,
   * or the orders on the screen.
   */
  protected readonly customerName = computed(() => {
    const id = this.filters().customerId;
    if (id === null) {
      return null;
    }

    const picked = this.picked();
    if (picked?.id === id) {
      return picked.name;
    }
    if (this.linked.hasValue()) {
      return this.linked.value().name;
    }

    return this.rows().find((order) => order.customerId === id)?.customerName ?? null;
  });

  private readonly searchInAddress = computed(() => this.filters().search);

  constructor() {
    // patchValue takes the fields the form has and skips the others.
    effect(() => this.form.patchValue(this.filters(), { emitEvent: false }));

    // Runs when the address gets another text, not after every filter. Text that is still being
    // typed stays, and so does a space at its end.
    effect(() => {
      const text = this.searchInAddress();
      if (this.search.value.trim() !== text) {
        this.search.setValue(text, { emitEvent: false });
      }
    });

    // The customer box and the customer filter replace each other. The focus would be lost with
    // the one that goes, so it moves to the one that comes.
    effect(() => {
      const next = this.removeButton() ?? this.customerBox() ?? this.searchBox();
      if (this.focusFollowsCustomer) {
        this.focusFollowsCustomer = false;
        (next.nativeElement as HTMLElement).focus();
      }
    });

    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      if (this.form.valid) {
        this.changed.emit(this.form.getRawValue());
      }
    });

    this.search.valueChanges
      .pipe(
        debounceTime(TYPING_PAUSE),
        map((text) => text.trim()),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => {
        if (search !== this.filters().search) {
          this.changed.emit({ search });
        }
      });
  }

  protected nameOf(choice: string | Customer): string {
    return typeof choice === 'string' ? choice : choice.name;
  }

  protected dateError(name: (typeof this.dates)[number]['name']): string {
    return this.form.controls[name].hasError('halfDate')
      ? HALF_DATE
      : 'Enter a date from 2000 to 2100.';
  }

  protected pick(customer: Customer): void {
    this.picked.set(customer);
    this.customerText.setValue('');
    this.focusFollowsCustomer = true;
    this.changed.emit({ customerId: customer.id });
  }

  protected removeCustomer(): void {
    this.focusFollowsCustomer = true;
    this.changed.emit({ customerId: null });
  }

  protected clear(): void {
    // The button can keep the focus while it is off, so a click still gets here.
    if (!this.noneActive()) {
      this.changed.emit(noFilters);
    }
  }
}
