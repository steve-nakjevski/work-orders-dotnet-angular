import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSortModule, Sort } from '@angular/material/sort';
import { ActivatedRoute, Router } from '@angular/router';
import {
  countActive,
  Direction,
  fromParams,
  ListFilters,
  PAGE_SIZES,
  SortField,
  toParams,
} from './list-filters';
import { StatusLabel } from './status-label';
import { Paged, priorityNames, WorkOrderListItem } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

/**
 * The list of work orders. The filters, the sort and the page live in the address of the page.
 * Every control writes there, and the list loads what the address says.
 */
@Component({
  selector: 'app-work-order-list',
  imports: [DatePipe, MatButtonModule, MatPaginatorModule, MatSortModule, StatusLabel],
  templateUrl: './work-order-list.html',
  styleUrl: './work-order-list.css',
})
export class WorkOrderList {
  private readonly api = inject(WorkOrdersApi);
  private readonly router = inject(Router);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });

  protected readonly filters = computed(() => fromParams(this.params()));
  protected readonly activeFilters = computed(() => countActive(this.filters()));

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
  protected readonly priorityNames = priorityNames;

  /** Any change but a change of page starts at the first page again. */
  protected apply(change: Partial<ListFilters>): void {
    const next = { ...this.filters(), page: 1, ...change };
    void this.router.navigate([], { queryParams: toParams(next) });
  }

  /** The names of the sorted columns are the names the API sorts by. */
  protected sortBy(sort: Sort): void {
    this.apply({ sort: sort.active as SortField, direction: sort.direction as Direction });
  }

  protected turn(event: PageEvent): void {
    const sizeChanged = event.pageSize !== this.filters().pageSize;
    this.apply(sizeChanged ? { pageSize: event.pageSize } : { page: event.pageIndex + 1 });
  }

  protected lastPage(result: Paged<WorkOrderListItem>): number {
    return Math.ceil(result.total / result.pageSize);
  }
}
