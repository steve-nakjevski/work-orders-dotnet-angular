import {
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  linkedSignal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, firstValueFrom, map } from 'rxjs';
import { EmailParts } from '../core/email-parts';
import { Empty } from '../core/empty';
import { Icon } from '../core/icon';
import { ListAddress } from '../core/list-address';
import { Loading } from '../core/loading';
import { Outcome, outcomeOf } from '../core/outcome';
import { Paged } from '../core/paged.model';
import { PAGE_SIZES, SEARCH_MAX } from '../core/paging';
import { TYPING_PAUSE } from '../core/typing';
import { ArchiveDialog, ArchiveDialogData } from './archive-dialog';
import { CustomerFilters, fromParams, toParams } from './customer-filters';
import { Customer } from './customer.model';
import { CustomersApi } from './customers.api';

/**
 * The customers, sorted by name. The search, the archived choice and the page live in the
 * address of the page, like the filters of the order list.
 */
/**
 * An answer with the filters it was asked for. The address changes before the next answer is
 * there, so the sentence of an empty list can't come from the address.
 */
type Answer = Paged<Customer> & { asked: CustomerFilters };

@Component({
  selector: 'app-customer-list',
  imports: [
    EmailParts,
    Empty,
    Icon,
    Loading,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatPaginatorModule,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './customer-list.html',
  styleUrl: './customer-list.css',
})
export class CustomerList {
  private readonly api = inject(CustomersApi);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });

  protected readonly filters = computed(() => fromParams(this.params()));
  private readonly searchInAddress = computed(() => this.filters().search);

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly searchMax = SEARCH_MAX;
  protected readonly pageSizes = PAGE_SIZES;

  /** Loads again when the address changes, and drops a request that is still under way. */
  protected readonly customers = rxResource({
    params: () => this.filters(),
    stream: ({ params }) =>
      this.api.list(params).pipe(map((result): Answer => ({ ...result, asked: params }))),
  });

  /** The last answer stays on the screen while the next one loads, so the list doesn't blink. */
  protected readonly shown = linkedSignal<Answer | undefined, Answer | undefined>({
    source: () => (this.customers.hasValue() ? this.customers.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  constructor() {
    const listAddress = inject(ListAddress);
    effect(() => listAddress.remember('customers', toParams(this.filters())));

    // Text that is still being typed stays, and so does a space at its end.
    effect(() => {
      const text = this.searchInAddress();
      if (this.search.value.trim() !== text) {
        this.search.setValue(text, { emitEvent: false });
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
          this.apply({ search });
        }
      });

    inject(DestroyRef).onDestroy(() => this.dialog.closeAll());
  }

  /**
   * Any change but a change of page starts at the first page again. The first text of a search
   * adds a step to the browser history and later texts replace it.
   */
  protected apply(change: Partial<CustomerFilters>): void {
    const now = this.filters();
    const next = { ...now, page: 1, ...change };
    const moreTyping = now.search !== '' && next.search !== '' && next.search !== now.search;
    void this.router.navigate([], { queryParams: toParams(next), replaceUrl: moreTyping });
  }

  /**
   * A button of the empty list. It goes away with the answer, so the focus moves to the heading
   * now and is not lost then.
   */
  protected change(change: Partial<CustomerFilters>): void {
    this.heading().nativeElement.focus();
    this.apply(change);
  }

  protected turn(event: PageEvent): void {
    const sizeChanged = event.pageSize !== this.filters().pageSize;
    this.apply(sizeChanged ? { pageSize: event.pageSize } : { page: event.pageIndex + 1 });
  }

  protected lastPage(result: Paged<Customer>): number {
    return Math.ceil(result.total / result.pageSize);
  }

  protected askToArchive(customer: Customer): void {
    const data: ArchiveDialogData = { name: customer.name, send: () => this.archive(customer) };
    const question = this.dialog.open<ArchiveDialog, ArchiveDialogData, boolean>(ArchiveDialog, {
      data,
      width: '420px',
    });

    // The dialog gives the focus back to the Archive button, and that button goes with the
    // customer. The heading stays.
    question.afterClosed().subscribe((archived) => {
      if (archived) {
        this.heading().nativeElement.focus();
      }
    });
  }

  /** A customer that is gone is not in the next list either, so that loads again too. */
  private async archive(customer: Customer): Promise<Outcome> {
    let outcome: Outcome = { kind: 'ok' };
    try {
      await firstValueFrom(this.api.archive(customer.id));
    } catch (error) {
      outcome = outcomeOf(error);
    }

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.customers.reload();
    }
    return outcome;
  }
}
