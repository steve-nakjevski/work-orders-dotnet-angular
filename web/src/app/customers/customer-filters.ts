import { ParamMap } from '@angular/router';
import { FIRST_PAGE, PAGE_SIZE, Paging, pagingOf } from '../core/paging';

/** What decides which customers the list shows. The address of the page is the only place that holds it. */
export interface CustomerFilters extends Paging {
  includeArchived: boolean;
}

export const defaults: CustomerFilters = {
  search: '',
  includeArchived: false,
  page: FIRST_PAGE,
  pageSize: PAGE_SIZE,
};

export function fromParams(params: ParamMap): CustomerFilters {
  return { ...pagingOf(params), includeArchived: params.get('includeArchived') === 'true' };
}

/** The query string for the address and for the API. Defaults are left out. */
export function toParams(filters: CustomerFilters): Record<string, string> {
  const params: Record<string, string> = {};

  for (const key of Object.keys(defaults) as (keyof CustomerFilters)[]) {
    if (filters[key] !== defaults[key]) {
      params[key] = String(filters[key]);
    }
  }

  return params;
}
