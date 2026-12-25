import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { statusNames } from '../work-orders/work-order.model';
import { withStatus } from './dashboard-links';
import { plural } from './dashboard-text';
import { DashboardNumbers } from './dashboard.model';

/**
 * The open orders by status as one bar. The legend has the numbers and the links. The segments
 * are the same links for the mouse, so the keyboard and a screen reader skip them.
 */
@Component({
  selector: 'app-status-bar',
  imports: [RouterLink],
  templateUrl: './status-bar.html',
  styleUrl: './status-bar.css',
})
export class StatusBar {
  readonly open = input.required<DashboardNumbers['open']>();

  protected readonly parts = computed(() =>
    this.open().map(({ status, count }) => ({
      status,
      count,
      name: statusNames[status],
      list: withStatus(status),
    })),
  );
  protected readonly segments = computed(() => this.parts().filter(({ count }) => count > 0));

  protected readonly plural = plural;
}
