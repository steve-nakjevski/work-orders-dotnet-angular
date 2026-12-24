import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NavigationStart, provideRouter, Router } from '@angular/router';
import {
  answerToken,
  BlankPage,
  fail,
  LOGIN_URL,
  LOGOUT_URL,
  manager,
  ME_URL,
  settle,
  TOKEN_URL,
} from '../testing/http';
import { Session } from './session';

describe('Session', () => {
  let session: Session;
  let http: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'work-orders', component: BlankPage },
        ]),
      ],
    });
    session = TestBed.inject(Session);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    await router.navigateByUrl('/work-orders?page=2');
  });

  afterEach(() => http.verify());

  async function startLoggedIn(): Promise<void> {
    const started = session.start();
    answerToken();
    await settle();
    http.expectOne(ME_URL).flush(manager);
    await started;
  }

  describe('start', () => {
    it('asks for a token and then for the user', async () => {
      const started = session.start();

      expect(session.state()).toBe('starting');
      http.expectNone(ME_URL);
      answerToken();
      await settle();
      http.expectOne(ME_URL).flush(manager);
      await started;

      expect(session.state()).toBe('ready');
      expect(session.user()).toEqual(manager);
    });

    it('takes a 401 as "not logged in", not as a login that ended', async () => {
      const started = session.start();
      answerToken();
      await settle();
      fail(http.expectOne(ME_URL), 401, { code: 'auth.not_logged_in' });
      await started;
      await settle();

      expect(session.state()).toBe('ready');
      expect(session.user()).toBeNull();
      expect(session.ended()).toBe(false);
      expect(router.url).toBe('/work-orders?page=2');
      http.expectNone(TOKEN_URL);
    });

    it.each([0, 500, 503])('says the API is unreachable on status %i', async (status) => {
      const started = session.start();
      answerToken();
      await settle();
      fail(http.expectOne(ME_URL), status);
      await started;

      expect(session.state()).toBe('unreachable');
      expect(session.user()).toBeNull();
    });

    it('can be tried again after the API was unreachable', async () => {
      const started = session.start();
      http.expectOne(TOKEN_URL).error(new ProgressEvent('error'));
      await settle();
      http.expectOne(ME_URL).error(new ProgressEvent('error'));
      await started;
      expect(session.state()).toBe('unreachable');

      await startLoggedIn();

      expect(session.state()).toBe('ready');
      expect(session.user()).toEqual(manager);
    });
  });

  describe('login', () => {
    it('sends the email and password, then gets the token of the new user', async () => {
      const loggedIn = session.login('manager@example.com', 'Demo-1234');
      await settle();

      const request = http.expectOne(LOGIN_URL);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ email: 'manager@example.com', password: 'Demo-1234' });
      request.flush(manager);
      await settle();

      expect(session.user()).toBeNull();
      answerToken();
      await loggedIn;

      expect(session.user()).toEqual(manager);
    });

    it('waits for a token that is on its way', async () => {
      await startLoggedIn();
      session.expire();
      const loggedIn = session.login('manager@example.com', 'Demo-1234');
      await settle();

      http.expectNone(LOGIN_URL);
      answerToken();
      await settle();

      http.expectOne(LOGIN_URL).flush(manager);
      await settle();
      answerToken();
      await loggedIn;
    });

    it('fails with the answer of the server and stays logged out', async () => {
      const loggedIn = session.login('manager@example.com', 'wrong');
      await settle();
      fail(http.expectOne(LOGIN_URL), 401, { code: 'auth.invalid_credentials' });

      await expect(loggedIn).rejects.toMatchObject({ status: 401 });
      expect(session.user()).toBeNull();
      expect(session.ended()).toBe(false);
      await settle();
      http.expectNone(TOKEN_URL);
    });
  });

  describe('logout', () => {
    it('tells the server, forgets the user, gets a new token and opens the login page', async () => {
      await startLoggedIn();

      const loggedOut = session.logout();
      const request = http.expectOne(LOGOUT_URL);
      expect(request.request.method).toBe('POST');
      request.flush(null, { status: 204, statusText: 'No Content' });
      await loggedOut;

      expect(session.user()).toBeNull();
      expect(router.url).toBe('/login');
      answerToken();
    });

    it('lands on the login page without an error when the login has already ended', async () => {
      await startLoggedIn();

      const loggedOut = session.logout();
      fail(http.expectOne(LOGOUT_URL), 401, { code: 'auth.not_logged_in' });
      await loggedOut;

      expect(session.user()).toBeNull();
      expect(session.ended()).toBe(false);
      expect(router.url).toBe('/login');
      answerToken();
    });

    it('keeps the user when the server could not be reached', async () => {
      await startLoggedIn();

      const loggedOut = session.logout();
      http.expectOne(LOGOUT_URL).error(new ProgressEvent('error'));

      await expect(loggedOut).rejects.toMatchObject({ status: 0 });
      expect(session.user()).toEqual(manager);
      expect(router.url).toBe('/work-orders?page=2');
    });
  });

  describe('expire', () => {
    it('forgets the user, remembers why, and opens the login page with the way back', async () => {
      await startLoggedIn();

      session.expire();
      await settle();

      expect(session.user()).toBeNull();
      expect(session.ended()).toBe(true);
      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fpage%3D2');
      answerToken();
    });

    it('asks for one token and goes to the login page once when it is called several times', async () => {
      await startLoggedIn();
      const navigations: string[] = [];
      router.events.subscribe((event) => {
        if (event instanceof NavigationStart) {
          navigations.push(router.url);
        }
      });

      session.expire();
      session.expire();
      session.expire();
      await settle();

      expect(http.match(TOKEN_URL)).toHaveLength(1);
      expect(navigations).toHaveLength(1);
    });

    it('is forgotten after the next login', async () => {
      await startLoggedIn();
      session.expire();
      answerToken();

      const loggedIn = session.login('manager@example.com', 'Demo-1234');
      await settle();
      http.expectOne(LOGIN_URL).flush(manager);
      await settle();
      answerToken();
      await loggedIn;

      expect(session.ended()).toBe(false);
    });
  });
});
