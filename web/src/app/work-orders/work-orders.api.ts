import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { ListFilters, toParams } from './list-filters';
import { Paged } from '../core/paged.model';
import {
  LineKind,
  LineValues,
  OrderValues,
  StatusAction,
  Technician,
  WorkOrder,
  WorkOrderListItem,
} from './work-order.model';

/**
 * The version says which state of the order the user saw. The server refuses a change with an
 * old one. Every change answers with the order as it is now.
 */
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

  get(id: string): Observable<WorkOrder> {
    return this.http.get<WorkOrder>(`/api/work-orders/${id}`);
  }

  create(values: OrderValues): Observable<WorkOrder> {
    return this.http.post<WorkOrder>('/api/work-orders', values);
  }

  update(id: string, values: OrderValues, version: number): Observable<WorkOrder> {
    return this.http.put<WorkOrder>(`/api/work-orders/${id}`, { ...values, version });
  }

  changeStatus(
    id: string,
    action: StatusAction,
    comment: string | null,
    version: number,
  ): Observable<WorkOrder> {
    return this.http.post<WorkOrder>(`/api/work-orders/${id}/status`, { action, comment, version });
  }

  /** No technician takes the one on the order off. */
  assign(id: string, technicianId: string | null, version: number): Observable<WorkOrder> {
    return this.http.put<WorkOrder>(`/api/work-orders/${id}/assignee`, { technicianId, version });
  }

  /** A note changes nothing on the order itself, so it needs no version. */
  addNote(id: string, text: string): Observable<WorkOrder> {
    return this.http.post<WorkOrder>(`/api/work-orders/${id}/notes`, { text });
  }

  addLine(id: string, kind: LineKind, line: LineValues, version: number): Observable<WorkOrder> {
    return this.http.post<WorkOrder>(`/api/work-orders/${id}/lines`, { kind, ...line, version });
  }

  updateLine(id: string, lineId: string, line: LineValues, version: number): Observable<WorkOrder> {
    return this.http.put<WorkOrder>(`/api/work-orders/${id}/lines/${lineId}`, { ...line, version });
  }

  removeLine(id: string, lineId: string, version: number): Observable<WorkOrder> {
    return this.http.delete<WorkOrder>(`/api/work-orders/${id}/lines/${lineId}`, {
      params: { version },
    });
  }
}
