import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { Session } from '../core/session';

export const TOKEN_URL = '/api/auth/antiforgery';
export const ME_URL = '/api/auth/me';
export const LOGIN_URL = '/api/auth/login';
export const LOGOUT_URL = '/api/auth/logout';

export const manager = { id: 'a1', displayName: 'Mara Lind', role: 'manager' } as const;

@Component({ template: '' })
export class BlankPage {}

/** Lets promises and navigations that are already under way finish. */
export const settle = () => new Promise<void>((resolve) => setTimeout(resolve));

export function answerToken(): void {
  TestBed.inject(HttpTestingController)
    .expectOne(TOKEN_URL)
    .flush(null, { status: 204, statusText: 'No Content' });
}

export function fail(request: TestRequest, status: number, body: object | null = null): void {
  request.flush(body, { status, statusText: 'Error' });
}

/** Starts the session the way the app does, with this user logged in. */
export async function startLoggedIn(user: object = manager): Promise<void> {
  const http = TestBed.inject(HttpTestingController);
  const started = TestBed.inject(Session).start();
  answerToken();
  await settle();
  http.expectOne(ME_URL).flush(user);
  await started;
}

/** Starts the session with nobody logged in. */
export async function startLoggedOut(): Promise<void> {
  const http = TestBed.inject(HttpTestingController);
  const started = TestBed.inject(Session).start();
  answerToken();
  await settle();
  fail(http.expectOne(ME_URL), 401, { code: 'auth.not_logged_in' });
  await started;
}

export const technician = { id: 'b2', displayName: 'Timo Berg', role: 'technician' } as const;
