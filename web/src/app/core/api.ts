import {
  HttpInterceptorFn,
  HttpXsrfTokenExtractor,
  provideHttpClient,
  withInterceptors,
  withXsrfConfiguration,
} from '@angular/common/http';
import { EnvironmentProviders, inject } from '@angular/core';
import { catchError, from, switchMap, tap, throwError } from 'rxjs';
import { apiErrorOf } from './api-error';
import { HANDLES_OWN_401, Session } from './session';

/** The names the API uses for the antiforgery cookie and header. */
const antiforgery = { cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' };

/** A 401 for a logged-in user means the server ended the login. */
export const loginEndedInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);

  return next(request).pipe(
    tap({
      error: (error) => {
        if (apiErrorOf(error).status === 401 && !request.context.get(HANDLES_OWN_401)) {
          session.expire();
        }
      },
    }),
  );
};

/**
 * The token belongs to the user. After a login in another tab the server refuses the old one.
 * Then this gets a new token and sends the request once more. The second try goes straight to
 * `next` and not through this function again, so it can't repeat.
 */
export const antiforgeryRetryInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const tokens = inject(HttpXsrfTokenExtractor);

  return next(request).pipe(
    catchError((error) => {
      if (apiErrorOf(error).code !== 'antiforgery.invalid') {
        return throwError(() => error);
      }

      return from(session.refreshToken()).pipe(
        switchMap(() => {
          // Angular already put the old token on this request, so the new one is set by hand.
          const token = tokens.getToken();
          return next(
            token ? request.clone({ setHeaders: { [antiforgery.headerName]: token } }) : request,
          );
        }),
      );
    }),
  );
};

export function provideApi(): EnvironmentProviders {
  return provideHttpClient(
    withXsrfConfiguration(antiforgery),
    withInterceptors([antiforgeryRetryInterceptor, loginEndedInterceptor]),
  );
}
