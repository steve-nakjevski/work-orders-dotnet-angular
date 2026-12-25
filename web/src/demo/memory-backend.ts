import {
  HttpBackend,
  HttpErrorResponse,
  HttpEvent,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, delay, dematerialize, materialize, defer, of, throwError } from 'rxjs';
import { Login, MemoryApi } from './memory-api';
import { sampleData } from './sample-data';

const USER = 'demo-user';

/** Only which of the two sample users was chosen. A new tab starts at the login page. */
const login: Login = {
  get userId() {
    return sessionStorage.getItem(USER);
  },
  set userId(id) {
    if (id) {
      sessionStorage.setItem(USER, id);
    } else {
      sessionStorage.removeItem(USER);
    }
  },
};

/**
 * Takes the place of the part of Angular that sends requests over the network. Everything
 * above it, the interceptors and the services too, is the same as in the full version.
 */
@Injectable()
export class MemoryBackend implements HttpBackend {
  private readonly api = new MemoryApi(sampleData(new Date()), login, () => new Date());

  handle(request: HttpRequest<unknown>): Observable<HttpEvent<unknown>> {
    // An answer from a server never comes in the same moment, and the pages may count on that.
    return defer(() => this.answer(request)).pipe(materialize(), delay(0), dematerialize());
  }

  private answer({ method, url, params, body }: HttpRequest<unknown>) {
    const answer = this.api.answer(method, url, params, body);
    return answer.status < 400
      ? of(new HttpResponse({ url, status: answer.status, body: answer.body }))
      : throwError(() => new HttpErrorResponse({ url, status: answer.status, error: answer.body }));
  }
}
