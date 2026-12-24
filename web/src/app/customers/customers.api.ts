import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { map, Observable } from 'rxjs';
import { Paged } from '../core/paged.model';
import { Customer } from './customer.model';

@Service()
export class CustomersApi {
  private readonly http = inject(HttpClient);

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

  /** Only a manager may ask. */
  get(id: string): Observable<Customer> {
    return this.http.get<Customer>(`/api/customers/${id}`);
  }
}
