import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { apiErrorOf, apiErrorOfFile } from './api-error';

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

describe('apiErrorOfFile', () => {
  const asFile = (body: string) => new Blob([body], { type: 'application/problem+json' });

  it('reads the problem out of an answer that came as a file', async () => {
    const error = await apiErrorOfFile(
      new HttpErrorResponse({
        status: 400,
        error: asFile('{"code":"request.invalid","detail":"Narrow the filters."}'),
      }),
    );

    expect(error.status).toBe(400);
    expect(error.code).toBe('request.invalid');
    expect(error.message).toBe('Narrow the filters.');
  });

  it('keeps the status when the file is not a problem', async () => {
    const error = await apiErrorOfFile(
      new HttpErrorResponse({ status: 502, error: asFile('<html>Bad gateway</html>') }),
    );

    expect(error.status).toBe(502);
    expect(error.message).toBeNull();
  });

  it('reads an answer without a file like any other', async () => {
    expect((await apiErrorOfFile(new HttpErrorResponse({ status: 0 }))).status).toBe(0);
  });
});
