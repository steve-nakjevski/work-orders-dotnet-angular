import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Session } from '../core/session';
import { defaults, ListFilters, toParams } from '../work-orders/list-filters';
import { statusNames } from '../work-orders/work-order.model';
import { DashboardApi } from './dashboard.api';

interface Card {
  name: string;
  count: number;
  /** The filters of the list that this number counts. */
  list: Record<string, string | string[]>;
}

const listWith = (filters: Partial<ListFilters>) => toParams({ ...defaults, ...filters });

/**
 * The start page. Every number is a link to the list with the filter that the server counted
 * with, so the list behind a number has that many orders.
 */
@Component({
  selector: 'app-dashboard',
  imports: [MatButtonModule, RouterLink],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class Dashboard {
  private readonly api = inject(DashboardApi);
  private readonly session = inject(Session);

  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly numbers = rxResource({ stream: () => this.api.numbers() });

  /** The days of the month come from the server, because the month is the company's month. */
  protected readonly cards = computed<Card[]>(() => {
    if (!this.numbers.hasValue()) {
      return [];
    }

    const numbers = this.numbers.value();
    return [
      ...numbers.open.map(({ status, count }) => ({
        name: statusNames[status],
        count,
        list: listWith({ status: [status] }),
      })),
      { name: 'Overdue', count: numbers.overdue, list: listWith({ overdue: true }) },
      {
        name: 'Completed this month',
        count: numbers.completedThisMonth,
        list: listWith({ completedFrom: numbers.monthStart, completedTo: numbers.monthEnd }),
      },
    ];
  });
}
