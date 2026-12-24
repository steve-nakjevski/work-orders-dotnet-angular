import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { map, Observable } from 'rxjs';
import { defaults, ListFilters, toParams } from './list-filters';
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

export interface ExportFile {
  content: Blob;
  name: string;
}

/** The server names the file with the company's date. */
function fileNameOf(disposition: string | null): string {
  return /filename="?([^";]+)"?/.exec(disposition ?? '')?.[1] ?? 'work-orders.xlsx';
}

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

  /**
   * The Excel file of every order that matches the filters, in the sort of the list. The page
   * and its size are left out, because the file has all pages. Only a manager may ask.
   */
  export(filters: ListFilters): Observable<ExportFile> {
    // The first page with the usual size is the plain address, so neither is sent.
    const params = toParams({ ...filters, page: defaults.page, pageSize: defaults.pageSize });

    return this.http
      .get('/api/work-orders/export', { params, responseType: 'blob', observe: 'response' })
      .pipe(
        map((response) => ({
          content: response.body ?? new Blob(),
          name: fileNameOf(response.headers.get('Content-Disposition')),
        })),
      );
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
