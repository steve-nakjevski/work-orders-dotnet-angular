import { ParamMap } from '@angular/router';

export const PAGE_SIZES = [10, 25, 50];
export const SEARCH_MAX = 100;

/** The same defaults as the API has, so a parameter that is left out means the same on both sides. */
export const FIRST_PAGE = 1;
export const PAGE_SIZE = 25;

const LAST_PAGE = 10_000;

export interface Paging {
  search: string;
  page: number;
  pageSize: number;
}

/**
 * Reads the search text and the page of a list from the query string. Anyone can type an
 * address, so a value that the API would refuse is dropped here and the list still loads.
 */
export function pagingOf(params: ParamMap): Paging {
  const page = wholeNumber(params.get('page'));
  const pageSize = wholeNumber(params.get('pageSize'));

  return {
    search: (params.get('search') ?? '').trim().slice(0, SEARCH_MAX),
    page: page >= FIRST_PAGE && page <= LAST_PAGE ? page : FIRST_PAGE,
    pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : PAGE_SIZE,
  };
}

function wholeNumber(value: string | null): number {
  return /^\d{1,5}$/.test(value ?? '') ? Number(value) : 0;
}
