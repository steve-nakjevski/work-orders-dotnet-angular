import { BreakpointObserver } from '@angular/cdk/layout';
import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import {
  countActive,
  Direction,
  fromParams,
  ListFilters,
  SortField,
  toParams,
} from './list-filters';
import { apiErrorOfFile } from '../core/api-error';
import { Paged } from '../core/paged.model';
import { saveFile } from '../core/save-file';
import { PAGE_SIZES } from '../core/paging';
import { Session } from '../core/session';
import { ListAddress } from '../core/list-address';
import { StatusLabel } from './status-label';
import { WorkOrderCards } from './work-order-cards';
import { WorkOrderFilters } from './work-order-filters';
import { priorityNames, WorkOrderListItem } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

/** Under this width the eight columns of the table get too narrow to read. */
const NARROW = '(max-width: 1023px)';

interface SortChoice {
  sort: SortField;
  direction: Direction;
  name: string;
}

/** The sorts of the column headers, for the cards that have no headers. */
const SORT_CHOICES: SortChoice[] = [
  { sort: 'number', direction: 'desc', name: 'Number, highest first' },
  { sort: 'number', direction: 'asc', name: 'Number, lowest first' },
  { sort: 'priority', direction: 'desc', name: 'Priority, highest first' },
  { sort: 'priority', direction: 'asc', name: 'Priority, lowest first' },
  { sort: 'dueDate', direction: 'asc', name: 'Due date, earliest first' },
  { sort: 'dueDate', direction: 'desc', name: 'Due date, latest first' },
  { sort: 'createdAt', direction: 'desc', name: 'Created, newest first' },
  { sort: 'createdAt', direction: 'asc', name: 'Created, oldest first' },
];

/**
 * The list of work orders. The filters, the sort and the page live in the address of the page.
 * Every control writes there, and the list loads what the address says.
 */
@Component({
  selector: 'app-work-order-list',
  imports: [
    DatePipe,
    MatButtonModule,
    MatFormFieldModule,
    MatPaginatorModule,
    MatSelectModule,
    MatSortModule,
    RouterLink,
    StatusLabel,
    WorkOrderCards,
    WorkOrderFilters,
  ],
  templateUrl: './work-order-list.html',
  styleUrl: './work-order-list.css',
})
export class WorkOrderList {
  private readonly api = inject(WorkOrdersApi);
  private readonly router = inject(Router);
  private readonly session = inject(Session);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });

  /**
   * A technician has no technician filter on the page. One in the address is left out, because
   * a list must not be filtered by something the user can't see or take away.
   */
  protected readonly filters = computed(() => {
    const filters = fromParams(this.params());
    return this.isManager() ? filters : { ...filters, technicianId: null };
  });
  /** A technician's list has only their own orders, so the technician column says nothing. */
  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly activeFilters = computed(() => countActive(this.filters()));

  /** A narrow screen gets cards in place of the table. */
  protected readonly narrow = toSignal(
    inject(BreakpointObserver)
      .observe(NARROW)
      .pipe(map((screen) => screen.matches)),
    { requireSync: true },
  );

  /**
   * On a narrow screen the filters start closed and leave the room to the orders. With a filter
   * in the address they start open, so the user sees what limits the list.
   */
  protected readonly filtersOpen = !this.narrow() || this.activeFilters() > 0;

  protected readonly sortChoices = SORT_CHOICES;
  protected readonly sortChoice = computed(() => {
    const { sort, direction } = this.filters();
    return SORT_CHOICES.find((choice) => choice.sort === sort && choice.direction === direction);
  });

  /** Loads again when the filters change, and drops a request that is still under way. */
  protected readonly orders = rxResource({
    params: () => this.filters(),
    stream: ({ params }) => this.api.list(params),
  });

  /** The last answer stays on the screen while the next one loads, so the table doesn't blink. */
  protected readonly shown = linkedSignal<
    Paged<WorkOrderListItem> | undefined,
    Paged<WorkOrderListItem> | undefined
  >({
    source: () => (this.orders.hasValue() ? this.orders.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  protected readonly pageSizes = PAGE_SIZES;

  protected readonly exporting = signal(false);
  protected readonly exportProblem = signal<string | null>(null);

  constructor() {
    // The details page links back to the list as the user left it.
    const listAddress = inject(ListAddress);
    effect(() => listAddress.remember('workOrders', toParams(this.filters())));

    // A message about an export belongs to the filters it was made with.
    effect(() => {
      this.filters();
      this.exportProblem.set(null);
    });
  }

  protected readonly priorityNames = priorityNames;

  /**
   * Any change but a change of page starts at the first page again.
   * The search box reports after every pause in the typing. The first text adds a step to the
   * browser history and later texts replace it, so Back leaves the search in one step.
   */
  protected apply(change: Partial<ListFilters>): void {
    const now = this.filters();
    const next = { ...now, page: 1, ...change };
    const moreTyping = now.search !== '' && next.search !== '' && next.search !== now.search;
    void this.router.navigate([], { queryParams: toParams(next), replaceUrl: moreTyping });
  }

  /**
   * Exports what the filters on the screen show, on all pages. A click while one export runs does
   * nothing. A refused export shows a message, and no file is saved.
   */
  protected async export(): Promise<void> {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.exportProblem.set(null);

    try {
      const file = await firstValueFrom(this.api.export(this.filters()));
      saveFile(file.content, file.name);
    } catch (caught) {
      const error = await apiErrorOfFile(caught);
      // After a 401 the login page opens, and it says that the login has ended.
      if (error.status !== 401) {
        const tooLong = error.status === 400 ? error.message : null;
        this.exportProblem.set(tooLong ?? 'The export did not work. Try again.');
      }
    } finally {
      this.exporting.set(false);
    }
  }

  /** The names of the sorted columns are the names the API sorts by. */
  protected sortBy(sort: Sort): void {
    this.apply({ sort: sort.active as SortField, direction: sort.direction as Direction });
  }

  protected sortWith(choice: SortChoice): void {
    this.apply({ sort: choice.sort, direction: choice.direction });
  }

  protected turn(event: PageEvent): void {
    const sizeChanged = event.pageSize !== this.filters().pageSize;
    this.apply(sizeChanged ? { pageSize: event.pageSize } : { page: event.pageIndex + 1 });
  }

  protected lastPage(result: Paged<WorkOrderListItem>): number {
    return Math.ceil(result.total / result.pageSize);
  }
}
