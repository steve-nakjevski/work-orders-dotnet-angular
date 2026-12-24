/** One page of a list, as the API sends it. */
export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}
