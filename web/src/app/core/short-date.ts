import { formatDate } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';

const LOCALE = 'en-US';

/**
 * A date as "Mar 29", or as "Mar 29, 2025" when it is not in the current year. The current
 * year is the year of the server's day, so the browser's clock decides nothing.
 */
@Pipe({ name: 'shortDate' })
export class ShortDate implements PipeTransform {
  /** @param today The day at the company, like "2026-04-01". */
  transform(value: string | null | undefined, today: string): string {
    if (!value) {
      return '';
    }

    const thisYear = formatDate(value, 'y', LOCALE) === today.slice(0, 4);
    return formatDate(value, thisYear ? 'MMM d' : 'mediumDate', LOCALE);
  }
}
