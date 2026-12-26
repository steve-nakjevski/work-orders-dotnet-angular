import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { plural } from '../core/due-text';
import { Loading } from '../core/loading';
import { Session } from '../core/session';
import { DashboardApi } from './dashboard.api';
import { AttentionList } from './attention-list';
import {
  dueThisWeek,
  dueToday,
  notAssigned,
  openOrders,
  overdueOrders,
  withStatus,
} from './dashboard-links';
import { share } from './dashboard-text';
import { DashboardNumbers } from './dashboard.model';
import { StatusBar } from './status-bar';
import { TechnicianBars } from './technician-bars';
import { WeekColumns } from './week-columns';

/**
 * The start page. Every number is a link to the list with the filter that the server counted
 * with, so the list behind a number has that many orders.
 */
@Component({
  selector: 'app-dashboard',
  imports: [
    AttentionList,
    Loading,
    MatButtonModule,
    RouterLink,
    StatusBar,
    TechnicianBars,
    WeekColumns,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class Dashboard {
  private readonly api = inject(DashboardApi);
  private readonly session = inject(Session);

  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly numbers = rxResource({ stream: () => this.api.numbers() });
  protected readonly shown = computed(() => {
    if (!this.numbers.hasValue()) {
      return null;
    }
    const numbers = this.numbers.value();
    return { numbers, cards: cardsOf(numbers) };
  });

  protected readonly plural = plural;
}

function cardsOf(numbers: DashboardNumbers) {
  const open = numbers.open.reduce((sum, { count }) => sum + count, 0);
  const { onTime, withDueDate } = numbers.doneOnTime;

  return {
    open: {
      count: open,
      list: openOrders(numbers),
      notAssigned: notAssigned(numbers),
      notAssignedList: withStatus('new'),
    },
    overdue: {
      count: numbers.overdue,
      list: overdueOrders(),
      share: open > 0 ? share(numbers.overdue, open) : null,
    },
    due: {
      count: numbers.dueThisWeek.count,
      list: dueThisWeek(numbers),
      today: numbers.dueThisWeek.dueToday,
      todayList: dueToday(numbers),
    },
    onTime: {
      count: onTime,
      of: withDueDate,
      share: withDueDate > 0 ? share(onTime, withDueDate) : null,
      percent: (onTime / withDueDate) * 100,
    },
  };
}
