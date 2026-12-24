import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { Session } from '../core/session';
import {
  answerToken,
  BlankPage,
  LOGIN_URL,
  manager,
  settle,
  startLoggedIn,
  startLoggedOut,
} from '../testing/http';
import { Page } from '../testing/page';
import { Login } from './login';

describe('Login', () => {
  let http: HttpTestingController;
  let router: Router;
  let harness: RouterTestingHarness;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: Login },
          { path: 'work-orders', component: BlankPage },
          { path: '', component: BlankPage, pathMatch: 'full' },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  async function open(url = '/login'): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = new Page(harness.fixture);
  }

  async function submit(email = 'manager@example.com', password = 'Demo-1234'): Promise<void> {
    await page.type('Email', email);
    await page.type('Password', password);
    await page.click('Log in');
    await settle();
  }

  async function answerLoginWith(user: object): Promise<void> {
    http.expectOne(LOGIN_URL).flush(user);
    await settle();
    answerToken();
    await settle();
    await harness.fixture.whenStable();
  }

  async function refuse(status: number, body: object | null = null, headers = {}): Promise<void> {
    http.expectOne(LOGIN_URL).flush(body, { status, statusText: 'Error', headers });
    await settle();
    await harness.fixture.whenStable();
  }

  describe('for a visitor', () => {
    beforeEach(async () => {
      await startLoggedOut();
      await open();
    });

    it('has a heading, two labelled fields and no message', () => {
      expect(page.root.querySelector('.app-name')?.textContent).toBe('Repair Shop');
      expect(page.root.querySelector('h1')?.textContent).toBe('Log in');
      expect(page.input('Email').type).toBe('email');
      expect(page.input('Email').autocomplete).toBe('username');
      expect(page.input('Password').type).toBe('password');
      expect(page.input('Password').autocomplete).toBe('current-password');
      expect(page.alerts()).toEqual([]);
      expect(page.text).not.toContain('Your login has ended');
    });

    it('asks for both fields and sends nothing when they are empty', async () => {
      await page.click('Log in');

      expect(page.text).toContain('Enter your email.');
      expect(page.text).toContain('Enter your password.');
      http.expectNone(LOGIN_URL);
    });

    it('sends the email and password as typed and opens the start page', async () => {
      await submit('manager@example.com', ' Demo-1234 ');

      const request = http.expectOne(LOGIN_URL);
      expect(request.request.body).toEqual({
        email: 'manager@example.com',
        password: ' Demo-1234 ',
      });
      request.flush(manager);
      await settle();
      answerToken();
      await settle();

      expect(router.url).toBe('/');
    });

    it('can be sent only once while it waits for the answer', async () => {
      await submit();

      expect(page.button('Log in').disabled).toBe(true);
      await page.click('Log in');
      await settle();

      await answerLoginWith(manager);
    });

    it('shows one message for a refused login and lets the user try again', async () => {
      await submit('manager@example.com', 'wrong');
      await refuse(401, { code: 'auth.invalid_credentials' });

      expect(page.alerts()).toEqual(['The email or the password is wrong.']);
      expect(page.button('Log in').disabled).toBe(false);
      expect(router.url).toBe('/login');

      await page.click('Log in');
      await settle();
      expect(page.alerts()).toEqual([]);
      await answerLoginWith(manager);
      expect(router.url).toBe('/');
    });

    it('says how long to wait after too many attempts', async () => {
      await submit();
      await refuse(429, { code: 'auth.too_many_attempts' }, { 'Retry-After': '42' });

      expect(page.alerts()).toEqual(['Too many attempts. Wait 42 seconds and try again.']);
    });

    it('says to wait a minute when the answer gives no time', async () => {
      await submit();
      await refuse(429);

      expect(page.alerts()).toEqual(['Too many attempts. Wait a minute and try again.']);
    });

    it('shows a message from the server next to its field until the field changes', async () => {
      await submit();
      await refuse(400, {
        code: 'request.invalid',
        errors: { email: ['The email can have up to 254 characters.'] },
      });

      expect(page.text).toContain('The email can have up to 254 characters.');
      expect(page.input('Email').getAttribute('aria-invalid')).toBe('true');
      expect(page.alerts()).toEqual([]);

      await page.type('Email', 'technician@example.com');

      expect(page.text).not.toContain('The email can have up to 254 characters.');
    });

    it.each([0, 500])('says the login did not work on status %i', async (status) => {
      await submit();
      await refuse(status);

      expect(page.alerts()).toEqual(['The login did not work. Try again in a moment.']);
    });
  });

  describe('the way back', () => {
    beforeEach(startLoggedOut);

    it('opens the address the user wanted', async () => {
      await open('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew');
      await submit();
      await answerLoginWith(manager);

      expect(router.url).toBe('/work-orders?status=new');
    });

    it('opens the start page when the address is outside the app', async () => {
      await open('/login?returnUrl=%2F%2Fexample.com');
      await submit();
      await answerLoginWith(manager);

      expect(router.url).toBe('/');
    });
  });

  it('says that the login has ended when that is why the user is here', async () => {
    await startLoggedIn();
    TestBed.inject(Session).expire();
    answerToken();
    await open();

    expect(page.text).toContain('Your login has ended. Log in again to continue.');

    await submit();
    await answerLoginWith(manager);
    expect(TestBed.inject(Session).ended()).toBe(false);
  });
});
