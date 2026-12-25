import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { completedBetween } from './dashboard-links';
import { shortDay } from './dashboard-text';
import { DashboardNumbers } from './dashboard.model';

/** The orders completed in each of the last eight weeks. A whole column is one link. */
@Component({
  selector: 'app-week-columns',
  imports: [RouterLink],
  templateUrl: './week-columns.html',
  styleUrl: './week-columns.css',
})
export class WeekColumns {
  readonly numbers = input.required<DashboardNumbers>();

  protected readonly month = computed(() => {
    const { completedThisMonth, monthStart, monthEnd } = this.numbers();
    return { count: completedThisMonth, list: completedBetween(monthStart, monthEnd) };
  });
  protected readonly weeks = computed(() => {
    const weeks = this.numbers().completedPerWeek;
    const highest = Math.max(...weeks.map(({ count }) => count));

    return weeks.map(({ from, to, count }, index) => {
      const isCurrent = index === weeks.length - 1;
      return {
        from,
        count,
        isCurrent,
        before: isCurrent ? '' : 'Week of ',
        day: isCurrent ? 'This week' : shortDay(from),
        after: isCurrent ? ' completed so far' : ' completed',
        list: completedBetween(from, to),
        height: (count / highest) * 100,
      };
    });
  });
}
