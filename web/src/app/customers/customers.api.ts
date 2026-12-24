import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { map, Observable } from 'rxjs';
import { Paged } from '../core/paged.model';
import { CustomerFilters, toParams } from './customer-filters';
import { Customer, CustomerValues } from './customer.model';

/** Only a manager may ask for any of these. */
@Service()
export class CustomersApi {
  private readonly http = inject(HttpClient);

  list(filters: CustomerFilters): Observable<Paged<Customer>> {
    return this.http.get<Paged<Customer>>('/api/customers', { params: toParams(filters) });
  }

  /**
   * The first customers with this text in the name, for a field that completes what is typed.
   * The filter of the order list asks for archived customers too, because their orders stay.
   */
  search(text: string, includeArchived: boolean): Observable<Customer[]> {
    return this.http
      .get<Paged<Customer>>('/api/customers', {
        params: { search: text, includeArchived, pageSize: 10 },
      })
      .pipe(map((page) => page.items));
  }

  get(id: string): Observable<Customer> {
    return this.http.get<Customer>(`/api/customers/${id}`);
  }

  create(values: CustomerValues): Observable<Customer> {
    return this.http.post<Customer>('/api/customers', values);
  }

  /** A customer has no version. The last save wins. */
  update(id: string, values: CustomerValues): Observable<Customer> {
    return this.http.put<Customer>(`/api/customers/${id}`, values);
  }

  /** Archiving an archived customer succeeds and changes nothing, so it is safe to send again. */
  archive(id: string): Observable<Customer> {
    return this.http.post<Customer>(`/api/customers/${id}/archive`, null);
  }
}
