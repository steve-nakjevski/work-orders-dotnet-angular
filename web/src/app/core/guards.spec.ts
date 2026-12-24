import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { BlankPage, startLoggedIn, startLoggedOut, technician } from '../testing/http';
import { provideApi } from './api';
import { loggedIn, loggedOut, managerOnly } from './guards';

@Component({ template: 'Not found' })
class NotFoundPage {}

describe('guards', () => {
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage, canActivate: [loggedOut] },
          { path: '', component: BlankPage, pathMatch: 'full' },
          { path: 'work-orders', component: BlankPage, canActivate: [loggedIn] },
          { path: 'customers', component: BlankPage, canMatch: [managerOnly] },
          { path: '**', component: NotFoundPage },
        ]),
      ],
    });
    router = TestBed.inject(Router);
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  describe('without a login', () => {
    beforeEach(startLoggedOut);

    it('sends a page to the login page and remembers the way back', async () => {
      await RouterTestingHarness.create('/work-orders?status=new');

      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew');
    });

    it('opens the login page', async () => {
      await RouterTestingHarness.create('/login');

      expect(router.url).toBe('/login');
    });
  });

  describe('with a login', () => {
    beforeEach(() => startLoggedIn());

    it('opens a page', async () => {
      await RouterTestingHarness.create('/work-orders');

      expect(router.url).toBe('/work-orders');
    });

    it('sends the login page on to the way back', async () => {
      await RouterTestingHarness.create('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew');

      expect(router.url).toBe('/work-orders?status=new');
    });

    it('sends the login page to the start page when the way back leaves the app', async () => {
      await RouterTestingHarness.create('/login?returnUrl=https:%2F%2Fexample.com');

      expect(router.url).toBe('/');
    });

    it('opens a page for managers', async () => {
      const harness = await RouterTestingHarness.create('/customers');

      expect(harness.routeNativeElement?.textContent).toBe('');
    });
  });

  describe('with a technician', () => {
    beforeEach(() => startLoggedIn(technician));

    it('has no page for managers, so the address is not found', async () => {
      const harness = await RouterTestingHarness.create('/customers');

      expect(router.url).toBe('/customers');
      expect(harness.routeNativeElement?.textContent).toBe('Not found');
    });
  });
});
