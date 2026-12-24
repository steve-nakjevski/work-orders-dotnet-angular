import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { ListFilters, toParams } from './list-filters';
import { Paged } from '../core/paged.model';
import { Technician, WorkOrderListItem } from './work-order.model';

@Service()
export class WorkOrdersApi {
  private readonly http = inject(HttpClient);

  list(filters: ListFilters): Observable<Paged<WorkOrderListItem>> {
    return this.http.get<Paged<WorkOrderListItem>>('/api/work-orders', {
      params: toParams(filters),
    });
  }

  /** The active technicians. Only a manager may ask. */
  technicians(): Observable<Technician[]> {
    return this.http.get<Technician[]>('/api/technicians');
  }
}
