import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { provideApi } from './core/api';
import { Session } from './core/session';
import {
  answerToken,
  LOGIN_URL,
  manager,
  ME_URL,
  nextRequestTo,
  ORDERS_URL,
  settle,
  startLoggedIn,
  startLoggedOut,
  technician,
  TECHNICIANS_URL,
  TOKEN_URL,
} from './testing/http';
import { Page } from './testing/page';

describe('App', () => {
  let http: HttpTestingController;
  let router: Router;
  let fixture: ComponentFixture<App>;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideApi(), provideHttpClientTesting(), provideRouter(routes)],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  async function open(url: string): Promise<void> {
    fixture = TestBed.createComponent(App);
    page = new Page(fixture);
    await router.navigateByUrl(url);
  }

  /**
   * A manager's list asks for the technicians and the orders as soon as it opens, and the page is
   * at rest after the answers.
   */
  async function answerList(): Promise<void> {
    (await nextRequestTo(TECHNICIANS_URL)).flush([]);
    (await nextRequestTo(ORDERS_URL)).flush({ items: [], page: 1, pageSize: 25, total: 0 });
    await fixture.whenStable();
  }

  const noNumbers = {
    open: [],
    overdue: 0,
    completedThisMonth: 0,
    monthStart: '2026-04-01',
    monthEnd: '2026-04-30',
  };

  async function answerDashboard(): Promise<void> {
    (await nextRequestTo('/api/dashboard')).flush(noNumbers);
    await fixture.whenStable();
  }

  async function logIn(): Promise<void> {
    await page.type('Email', 'manager@example.com');
    await page.type('Password', 'Demo-1234');
    await page.click('Log in');
    await settle();
    http.expectOne(LOGIN_URL).flush(manager);
    await settle();
    answerToken();
    await settle();
  }

  async function startUnreachable(): Promise<void> {
    const started = TestBed.inject(Session).start();
    http.expectOne(TOKEN_URL).error(new ProgressEvent('error'));
    await settle();
    http.expectOne(ME_URL).error(new ProgressEvent('error'));
    await started;
  }

  it('opens the login page for a visitor', async () => {
    await startLoggedOut();
    await open('/');
    await fixture.whenStable();

    expect(router.url).toBe('/login?returnUrl=%2Fdashboard');
    expect(page.root.querySelector('h1')?.textContent).toBe('Log in');
  });

  it('opens the dashboard inside the layout for a user', async () => {
    await startLoggedIn();
    await open('/');
    await answerDashboard();

    expect(router.url).toBe('/dashboard');
    expect(page.root.querySelector('header')?.textContent).toContain('Mara Lind');
    expect(page.root.querySelector('main h1')?.textContent).toBe('Dashboard');
  });

  it('opens the dashboard for a technician too', async () => {
    await startLoggedIn(technician);
    await open('/');
    await answerDashboard();

    expect(router.url).toBe('/dashboard');
  });

  describe('after a login', () => {
    beforeEach(startLoggedOut);

    it('opens the dashboard when the user asked for no page', async () => {
      await open('/login');
      await fixture.whenStable();

      await logIn();
      await answerDashboard();

      expect(router.url).toBe('/dashboard');
    });

    it('opens the page the user asked for, not the dashboard', async () => {
      await open('/work-orders?status=new');
      await fixture.whenStable();
      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew');

      await logIn();
      await answerList();

      expect(router.url).toBe('/work-orders?status=new');
      expect(page.root.querySelector('main h1')?.textContent).toBe('Work orders');
    });
  });

  it('says that a page does not exist, inside the layout', async () => {
    await startLoggedIn();
    await open('/nothing-here');
    await fixture.whenStable();

    expect(page.root.querySelector('main h1')?.textContent).toBe('Page not found');
    expect(page.link('Go to the work orders').getAttribute('href')).toBe('/work-orders');
  });

  it('asks a visitor to log in before it says that a page does not exist', async () => {
    await startLoggedOut();
    await open('/nothing-here');
    await fixture.whenStable();

    expect(router.url).toBe('/login?returnUrl=%2Fnothing-here');
  });

  describe('pages for managers', () => {
    const id = '5c1f0a9e-8d7c-4b6a-9f5e-4d3c2b1a0f9e';
    const addresses = [
      '/customers',
      '/customers/new',
      `/customers/${id}/edit`,
      '/work-orders/new',
      `/work-orders/${id}/edit`,
      '/reports/monthly',
      '/reports/monthly?year=2026&month=3',
    ];

    // afterEach checks that no request was sent.
    for (const address of addresses) {
      it(`are not found by a technician at ${address}`, async () => {
        await startLoggedIn(technician);
        await open(address);
        await fixture.whenStable();

        expect(router.url).toBe(address);
        expect(page.root.querySelector('main h1')?.textContent).toBe('Page not found');
      });
    }

    it('open the form for a new order for a manager', async () => {
      await startLoggedIn();
      await open('/work-orders/new');
      await fixture.whenStable();

      expect(page.root.querySelector('main h1')?.textContent).toBe('New work order');
    });

    it('open the form for a new customer for a manager', async () => {
      await startLoggedIn();
      await open('/customers/new');
      await fixture.whenStable();

      expect(page.root.querySelector('main h1')?.textContent).toBe('New customer');
    });
  });

  describe('when the API can not be reached at start', () => {
    beforeEach(async () => {
      await startUnreachable();
      await open('/work-orders?status=new');
      await fixture.whenStable();
    });

    it('shows a message with Retry instead of an empty page', () => {
      expect(page.root.querySelector('.app-name')?.textContent).toBe('Repair Shop');
      expect(page.root.querySelector('h1')?.textContent).toBe('No connection');
      expect(page.alerts()).toEqual(['The server can not be reached. Check your connection.']);
      expect(page.button('Retry')).toBeTruthy();
      expect(page.text).not.toContain('Log in');
    });

    it('opens the page the user asked for after a Retry that works', async () => {
      await page.click('Retry');
      answerToken();
      await settle();
      http.expectOne(ME_URL).flush(manager);
      await answerList();

      expect(router.url).toBe('/work-orders?status=new');
      expect(page.root.querySelector('main h1')?.textContent).toBe('Work orders');
      expect(page.alerts()).toEqual([]);
    });

    it('opens the login page after a Retry that finds no login', async () => {
      await page.click('Retry');
      answerToken();
      await settle();
      http.expectOne(ME_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle();
      await fixture.whenStable();

      expect(page.root.querySelector('h1')?.textContent).toBe('Log in');
    });

    it('keeps the message after a Retry that fails again', async () => {
      await page.click('Retry');
      expect(page.text).toContain('Loading');
      answerToken();
      await settle();
      http.expectOne(ME_URL).error(new ProgressEvent('error'));
      await settle();
      await fixture.whenStable();

      expect(page.alerts()).toEqual(['The server can not be reached. Check your connection.']);
    });
  });
});
