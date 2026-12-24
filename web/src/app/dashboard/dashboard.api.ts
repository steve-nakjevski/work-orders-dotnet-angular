import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { DashboardNumbers } from './dashboard.model';

@Service()
export class DashboardApi {
  private readonly http = inject(HttpClient);

  numbers(): Observable<DashboardNumbers> {
    return this.http.get<DashboardNumbers>('/api/dashboard');
  }
}
