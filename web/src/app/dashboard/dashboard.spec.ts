import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { CurrentUser } from '../core/user.model';
import {
  answerToken,
  BlankPage,
  fail,
  manager,
  nextRequestTo,
  settle,
  startLoggedIn,
  technician,
} from '../testing/http';
import { Page } from '../testing/page';
import { Dashboard } from './dashboard';
import { DashboardNumbers } from './dashboard.model';

const DASHBOARD_URL = '/api/dashboard';

const numbers: DashboardNumbers = {
  today: '2026-04-15',
  open: [
    { status: 'new', count: 2 },
    { status: 'assigned', count: 3 },
    { status: 'inProgress', count: 4 },
    { status: 'waitingForParts', count: 0 },
  ],
  overdue: 5,
  dueThisWeek: { from: '2026-04-13', to: '2026-04-19', count: 3, dueToday: 1 },
  doneOnTime: { onTime: 9, withDueDate: 11 },
  completedThisMonth: 17,
  monthStart: '2026-04-01',
  monthEnd: '2026-04-30',
  completedPerWeek: [],
  openPerTechnician: [],
  needsAttention: [],
};

describe('Dashboard', () => {
  let router: Router;
  let harness: RouterTestingHarness;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'dashboard', component: Dashboard },
          { path: 'work-orders', component: BlankPage },
        ]),
      ],
    });
    router = TestBed.inject(Router);
  });

  async function open(user: CurrentUser = manager): Promise<void> {
    await startLoggedIn(user);
    harness = await RouterTestingHarness.create('/dashboard');
    page = new Page(harness.fixture);
  }

  async function show(answer = numbers, user: CurrentUser = manager): Promise<void> {
    await open(user);
    (await nextRequestTo(DASHBOARD_URL)).flush(answer);
    await harness.fixture.whenStable();
  }

  /** Each card as its name and its number. */
  const cards = () =>
    Array.from(page.root.querySelectorAll('.cards a')).map((card) => [
      card.querySelector('.name')?.textContent?.trim(),
      card.querySelector('.count')?.textContent?.trim(),
    ]);

  const addressOf = (name: string) =>
    Array.from(page.root.querySelectorAll('.cards a'))
      .find((card) => card.querySelector('.name')?.textContent?.trim() === name)
      ?.getAttribute('href');

  it('says that it loads until the answer is there', async () => {
    await open();

    expect(page.root.querySelector('h1')?.textContent).toBe('Dashboard');
    expect(page.text).toContain('Loading...');
    expect(cards()).toEqual([]);

    (await nextRequestTo(DASHBOARD_URL)).flush(numbers);
    await harness.fixture.whenStable();

    expect(page.text).not.toContain('Loading...');
  });

  it('shows the numbers of the server, also a zero', async () => {
    await show();

    expect(cards()).toEqual([
      ['New', '2'],
      ['Assigned', '3'],
      ['In progress', '4'],
      ['Waiting for parts', '0'],
      ['Overdue', '5'],
      ['Completed this month', '17'],
    ]);
  });

  it('says whose orders the numbers count', async () => {
    await show();
    expect(page.text).toContain('All work orders of the company.');
  });

  it('tells a technician that the numbers are their own orders', async () => {
    await show(numbers, technician);

    expect(page.text).toContain('Your work orders.');
    expect(cards()).toHaveLength(6);
  });

  it('links each open status to the list with that status', async () => {
    await show();

    expect(addressOf('New')).toBe('/work-orders?status=new');
    expect(addressOf('Assigned')).toBe('/work-orders?status=assigned');
    expect(addressOf('In progress')).toBe('/work-orders?status=inProgress');
    expect(addressOf('Waiting for parts')).toBe('/work-orders?status=waitingForParts');
  });

  it('links the overdue number to the list of overdue orders', async () => {
    await show();

    expect(addressOf('Overdue')).toBe('/work-orders?overdue=true');
  });

  it('links the completed number with the days of the month the server sent', async () => {
    await show({ ...numbers, monthStart: '2026-02-01', monthEnd: '2026-02-28' });

    expect(addressOf('Completed this month')).toBe(
      '/work-orders?completedFrom=2026-02-01&completedTo=2026-02-28',
    );
  });

  it('opens the list when a card is used', async () => {
    await show();

    page.root.querySelector<HTMLAnchorElement>('.cards a')?.click();
    await settle();

    expect(router.url).toBe('/work-orders?status=new');
  });

  describe('when the request fails', () => {
    beforeEach(async () => {
      await open();
      fail(await nextRequestTo(DASHBOARD_URL), 500);
      await harness.fixture.whenStable();
    });

    it('says so and offers Retry', () => {
      expect(page.alerts()).toEqual(['The dashboard could not be loaded.']);
      expect(cards()).toEqual([]);
    });

    it('loads again after Retry', async () => {
      page.button('Retry').click();
      (await nextRequestTo(DASHBOARD_URL)).flush(numbers);
      await harness.fixture.whenStable();

      expect(page.alerts()).toEqual([]);
      expect(cards()).toHaveLength(6);
    });
  });

  it('opens the login page when the login has ended', async () => {
    await open();

    fail(await nextRequestTo(DASHBOARD_URL), 401, { code: 'auth.not_logged_in' });
    await settle();

    expect(router.url).toBe('/login?returnUrl=%2Fdashboard');
    answerToken();
  });
});
