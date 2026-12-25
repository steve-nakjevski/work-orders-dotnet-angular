import { BreakpointObserver } from '@angular/cdk/layout';
import {
  Component,
  computed,
  effect,
  ElementRef,
  inject,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { ExportButton } from './export-button';
import {
  countActive,
  Direction,
  fromParams,
  ListFilters,
  noFilters,
  SortField,
  toParams,
} from './list-filters';
import { Empty } from '../core/empty';
import { Icon } from '../core/icon';
import { Loading } from '../core/loading';
import { PAGE_SIZES } from '../core/paging';
import { Session } from '../core/session';
import { ShortDate } from '../core/short-date';
import { ListAddress } from '../core/list-address';
import { DueMark } from './due-mark';
import { StatusLabel } from './status-label';
import { TechnicianName } from './technician-name';
import { WorkOrderCards } from './work-order-cards';
import { WorkOrderFilters } from './work-order-filters';
import { priorityNames, WorkOrderListResult } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

/** Under this width the eight columns of the table get too narrow to read next to the sidebar. */
const NARROW = '(max-width: 1279px)';

/**
 * An answer, and whether it was asked for with a filter. The address changes before the next
 * answer is there, so the answer on the screen can't take this from the address.
 */
type Answer = WorkOrderListResult & { filtered: boolean };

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
    DueMark,
    Empty,
    ExportButton,
    Icon,
    Loading,
    MatButtonModule,
    MatFormFieldModule,
    MatPaginatorModule,
    MatSelectModule,
    MatSortModule,
    RouterLink,
    ShortDate,
    StatusLabel,
    TechnicianName,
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

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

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
    stream: ({ params }) =>
      this.api
        .list(params)
        .pipe(map((result): Answer => ({ ...result, filtered: countActive(params) > 0 }))),
  });

  /** The last answer stays on the screen while the next one loads, so the table doesn't blink. */
  protected readonly shown = linkedSignal<Answer | undefined, Answer | undefined>({
    source: () => (this.orders.hasValue() ? this.orders.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  protected readonly pageSizes = PAGE_SIZES;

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
   * The button of the empty list. It goes away with the answer, so the focus moves to the
   * heading now and is not lost then.
   */
  protected clearFilters(): void {
    this.heading().nativeElement.focus();
    this.apply(noFilters);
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

  protected lastPage(result: WorkOrderListResult): number {
    return Math.ceil(result.total / result.pageSize);
  }
}
