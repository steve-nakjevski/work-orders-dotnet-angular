import { BreakpointObserver } from '@angular/cdk/layout';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { Icon } from '../core/icon';
import { Loading } from '../core/loading';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { map } from 'rxjs';
import { Month, MonthlyReportRow } from './report.model';
import { ReportsApi } from './reports.api';
import { ShareBar } from './share-bar';

/** The months the server takes. */
const FIRST: Month = { year: 2000, month: 1 };
const LAST: Month = { year: 2100, month: 12 };

/** Under this width the six columns no longer fit next to each other. */
const NARROW = '(max-width: 599px)';

const highestOf = (rows: MonthlyReportRow[], value: (row: MonthlyReportRow) => number) =>
  Math.max(0, ...rows.map(value));

const whole = (text: string | null) => (text !== null && /^\d+$/.test(text) ? Number(text) : null);

/** Months counted from the year 0, so that two months compare and step like plain numbers. */
const count = ({ year, month }: Month) => year * 12 + month - 1;

/** The month of the address. A wrong or half month counts as no month. */
function monthOf(params: ParamMap): Month | null {
  const year = whole(params.get('year'));
  const month = whole(params.get('month'));
  if (year === null || month === null || month < 1 || month > 12) {
    return null;
  }

  const asked = { year, month };
  return count(asked) >= count(FIRST) && count(asked) <= count(LAST) ? asked : null;
}

/**
 * One row per technician for one month. The month lives in the address. Without one the server
 * picks the current month of the company and names it in the answer, so the page never works out
 * what "this month" is.
 */
@Component({
  selector: 'app-monthly-report',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, Icon, Loading, MatButtonModule, ShareBar],
  templateUrl: './monthly-report.html',
  styleUrl: './monthly-report.css',
})
export class MonthlyReport {
  private readonly api = inject(ReportsApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  private readonly asked = computed(() => monthOf(this.params()));

  protected readonly report = rxResource({
    params: () => ({ month: this.asked() }),
    stream: ({ params }) => this.api.monthly(params.month),
  });

  /** A narrow screen gets cards in place of the table. */
  protected readonly narrow = toSignal(
    inject(BreakpointObserver)
      .observe(NARROW)
      .pipe(map((screen) => screen.matches)),
    { requireSync: true },
  );

  private readonly shown = computed<Month | null>(
    () => this.asked() ?? (this.report.hasValue() ? this.report.value() : null),
  );

  /** The first day of the month, as a day like "2026-03-01" for the date pipe. */
  protected readonly firstDay = computed(() => {
    const shown = this.shown();
    return shown && `${shown.year}-${String(shown.month).padStart(2, '0')}-01`;
  });

  protected readonly previous = computed(() => this.step(-1));
  protected readonly next = computed(() => this.step(1));

  protected readonly nothingCompleted = computed(
    () => this.report.hasValue() && this.report.value().rows.every((row) => row.completed === 0),
  );

  /** The highest value of each column with bars. It is the full width of a bar. */
  protected readonly highest = computed(() => {
    const rows = this.report.hasValue() ? this.report.value().rows : [];
    return {
      completed: highestOf(rows, (row) => row.completed),
      labourTotal: highestOf(rows, (row) => row.labourTotal),
      partsTotal: highestOf(rows, (row) => row.partsTotal),
    };
  });

  protected go(month: Month | null): void {
    if (month) {
      void this.router.navigate([], { relativeTo: this.route, queryParams: month });
    }
  }

  /** The month before or after the one on the screen, or null at the ends. */
  private step(months: number): Month | null {
    const shown = this.shown();
    if (!shown) {
      return null;
    }

    const target = count(shown) + months;
    return target >= count(FIRST) && target <= count(LAST)
      ? { year: Math.floor(target / 12), month: (target % 12) + 1 }
      : null;
  }
}
