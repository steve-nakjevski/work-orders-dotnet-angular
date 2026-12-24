import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { apiErrorOf } from './api-error';

describe('apiErrorOf', () => {
  it('reads the status, the code and the field messages of a problem answer', () => {
    const error = apiErrorOf(
      new HttpErrorResponse({
        status: 400,
        error: {
          code: 'request.invalid',
          detail: 'Some fields are not valid.',
          errors: { email: ['Enter your email.'] },
        },
      }),
    );

    expect(error).toEqual({
      status: 400,
      code: 'request.invalid',
      message: 'Some fields are not valid.',
      fieldErrors: { email: ['Enter your email.'] },
      retryAfterSeconds: null,
    });
  });

  it('reads the seconds to wait from Retry-After', () => {
    const error = apiErrorOf(
      new HttpErrorResponse({ status: 429, headers: new HttpHeaders({ 'Retry-After': '42' }) }),
    );

    expect(error.retryAfterSeconds).toBe(42);
  });

  it('answers status 0 without a code when the server gave no problem answer', () => {
    expect(
      apiErrorOf(new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') })),
    ).toEqual({ status: 0, code: null, message: null, fieldErrors: {}, retryAfterSeconds: null });
    expect(apiErrorOf(new Error('broken')).status).toBe(0);
    expect(apiErrorOf(new HttpErrorResponse({ status: 502, error: '<html>' })).code).toBeNull();
  });
});
