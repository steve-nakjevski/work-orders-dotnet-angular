import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { Month, MonthlyReport } from './report.model';

@Service()
export class ReportsApi {
  private readonly http = inject(HttpClient);

  /** Without a month the server answers with the current month of the company. */
  monthly(month: Month | null): Observable<MonthlyReport> {
    return this.http.get<MonthlyReport>('/api/reports/monthly', { params: { ...month } });
  }
}
