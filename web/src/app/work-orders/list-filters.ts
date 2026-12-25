import { ParamMap } from '@angular/router';
import { FIRST_PAGE, PAGE_SIZE, pagingOf } from '../core/paging';
import { PRIORITIES, Priority, STATUSES, WorkOrderStatus } from './work-order.model';

export const SORTS = ['number', 'priority', 'dueDate', 'createdAt'] as const;
export type SortField = (typeof SORTS)[number];

export const DIRECTIONS = ['asc', 'desc'] as const;
export type Direction = (typeof DIRECTIONS)[number];

const YEAR_MIN = 2000;
const YEAR_MAX = 2100;

/**
 * Everything that decides which orders the list shows. The address of the page is the only place
 * that holds it, so a link, the Back button and a reload all give the same list.
 * A date is a day like "2026-03-29", or empty.
 */
export interface ListFilters {
  status: WorkOrderStatus[];
  priority: Priority | null;
  technicianId: string | null;
  customerId: string | null;
  overdue: boolean;
  createdFrom: string;
  createdTo: string;
  completedFrom: string;
  completedTo: string;
  dueFrom: string;
  dueTo: string;
  search: string;
  sort: SortField;
  direction: Direction;
  page: number;
  pageSize: number;
}

/** The filters without the sort and the page. "Clear filters" sets these. */
export const noFilters: Omit<ListFilters, 'sort' | 'direction' | 'page' | 'pageSize'> = {
  status: [],
  priority: null,
  technicianId: null,
  customerId: null,
  overdue: false,
  createdFrom: '',
  createdTo: '',
  completedFrom: '',
  completedTo: '',
  dueFrom: '',
  dueTo: '',
  search: '',
};

export const defaults: ListFilters = {
  ...noFilters,
  sort: 'number',
  direction: 'desc',
  page: FIRST_PAGE,
  pageSize: PAGE_SIZE,
};

/**
 * Reads the filters from the query string. Anyone can type an address, so a value that the API
 * would refuse is dropped here and the list still loads.
 */
export function fromParams(params: ParamMap): ListFilters {
  const status = params.getAll('status');

  return {
    ...pagingOf(params),
    status: STATUSES.filter((choice) => status.includes(choice)),
    priority: choice(PRIORITIES, params.get('priority')),
    technicianId: id(params.get('technicianId')),
    customerId: id(params.get('customerId')),
    overdue: params.get('overdue') === 'true',
    createdFrom: day(params.get('createdFrom')),
    createdTo: day(params.get('createdTo')),
    completedFrom: day(params.get('completedFrom')),
    completedTo: day(params.get('completedTo')),
    dueFrom: day(params.get('dueFrom')),
    dueTo: day(params.get('dueTo')),
    sort: choice(SORTS, params.get('sort')) ?? defaults.sort,
    direction: choice(DIRECTIONS, params.get('direction')) ?? defaults.direction,
  };
}

/** The query string for the address and for the API. Defaults are left out, so a plain list has a plain address. */
export function toParams(filters: ListFilters): Record<string, string | string[]> {
  const params: Record<string, string | string[]> = {};

  for (const key of Object.keys(defaults) as (keyof ListFilters)[]) {
    const value = filters[key];
    if (differs(filters, key)) {
      params[key] = Array.isArray(value) ? value : String(value);
    }
  }

  return params;
}

/** How many filters are set. The sort and the page are not filters. */
export function countActive(filters: ListFilters): number {
  const keys = Object.keys(noFilters) as (keyof ListFilters)[];
  return keys.filter((key) => differs(filters, key)).length;
}

export function isDay(text: string): boolean {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(text);
  if (!match) {
    return false;
  }

  const [year, month, dayOfMonth] = match.slice(1).map(Number);
  // JavaScript turns 30 February into 2 March, so a day that does not exist comes back changed.
  const date = new Date(Date.UTC(year, month - 1, dayOfMonth));
  return (
    year >= YEAR_MIN &&
    year <= YEAR_MAX &&
    date.getUTCMonth() === month - 1 &&
    date.getUTCDate() === dayOfMonth
  );
}

/** Text compares a list of statuses too, and the values are all short. */
function differs(filters: ListFilters, key: keyof ListFilters): boolean {
  return String(filters[key]) !== String(defaults[key]);
}

function choice<T extends string>(choices: readonly T[], value: string | null): T | null {
  return choices.find((item) => item === value) ?? null;
}

function id(value: string | null): string | null {
  const isId = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(value ?? '');
  return isId ? value : null;
}

function day(value: string | null): string {
  return value !== null && isDay(value) ? value : '';
}
