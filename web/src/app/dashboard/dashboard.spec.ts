import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { CurrentUser } from '../core/user.model';
import { numbers, ownNumbers, TIMO_ROW } from '../testing/dashboard';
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

  async function show(answer = numbers(), user: CurrentUser = manager): Promise<void> {
    await open(user);
    (await nextRequestTo(DASHBOARD_URL)).flush(answer);
    await harness.fixture.whenStable();
  }

  const showOwn = (answer: DashboardNumbers = ownNumbers()) => show(answer, technician);

  /** One card, found by its name. */
  function card(name: string): Page {
    return new Page(harness.fixture, () => {
      const names = Array.from(page.root.querySelectorAll('.card .name'));
      return (
        names.find((item) => item.textContent?.trim() === name)?.closest<HTMLElement>('.card') ??
        null
      );
    });
  }

  const cardNames = () =>
    Array.from(page.root.querySelectorAll('.card .name')).map((name) => name.textContent?.trim());
  /** The texts of a card, one for each line. */
  const lines = (name: string) =>
    Array.from(card(name).root.children)
      .map((line) => (line.textContent ?? '').replace(/\s+/g, ' ').trim())
      .filter((line) => line !== '');
  const sections = () =>
    Array.from(page.root.querySelectorAll('h2')).map((title) => title.textContent?.trim());
  const addresses = (part: Page) =>
    Array.from(part.root.querySelectorAll('a')).map((link) => link.getAttribute('href'));
  const openStatuses = 'status=new&status=assigned&status=inProgress&status=waitingForParts';
  const noOpenOrders = numbers().open.map(({ status }) => ({ status, count: 0 }));

  it('says that it loads until the answer is there', async () => {
    await open();

    expect(page.root.querySelector('h1')?.textContent).toBe('Dashboard');
    expect(page.text).toContain('Loading...');
    expect(page.root.querySelector('app-loading .tiles')).not.toBeNull();
    expect(cardNames()).toEqual([]);

    (await nextRequestTo(DASHBOARD_URL)).flush(numbers());
    await harness.fixture.whenStable();

    expect(page.text).not.toContain('Loading...');
    expect(cardNames()).toEqual(['Open', 'Overdue', 'Due this week', 'Done on time']);
  });

  it('says whose orders the numbers count', async () => {
    await show();
    expect(page.text).toContain('All work orders of the company.');
  });

  it('tells a technician that the numbers are their own orders', async () => {
    await showOwn();

    expect(page.text).toContain('Your work orders.');
    expect(cardNames()).toHaveLength(4);
  });

  it('opens the list when the number of a card is used', async () => {
    await show();

    card('Overdue').link('Overdue: 5 orders').click();
    await settle();

    expect(router.url).toBe('/work-orders?overdue=true');
  });

  describe('the card Open', () => {
    it('adds up the open statuses and links to all of them', async () => {
      await show();

      expect(card('Open').link('Open: 9 orders').getAttribute('href')).toBe(
        `/work-orders?${openStatuses}`,
      );
    });

    it('has the new orders below it, because they are the ones without a technician', async () => {
      await show();

      expect(card('Open').link('2 not assigned').getAttribute('href')).toBe(
        '/work-orders?status=new',
      );
    });

    it('says nothing about orders without a technician to a technician', async () => {
      await showOwn();

      expect(lines('Open')).toEqual(['Open', 'Open: 7 orders', 'Assigned to you']);
      expect(addresses(card('Open'))).toEqual([`/work-orders?${openStatuses}`]);
    });

    it('shows a zero', async () => {
      await show(numbers({ open: noOpenOrders, overdue: 0 }));

      expect(card('Open').link('Open: 0 orders')).toBeTruthy();
      expect(card('Open').link('0 not assigned')).toBeTruthy();
    });
  });

  describe('the card Overdue', () => {
    const number = () => card('Overdue').root.querySelector('.count');

    it('is red and has the share of the open orders', async () => {
      await show();

      expect(lines('Overdue')).toEqual(['Overdue', 'Overdue: 5 orders', '56% of open orders']);
      expect(addresses(card('Overdue'))).toEqual(['/work-orders?overdue=true']);
      expect(number()?.classList).toContain('late');
    });

    it('is not red at zero', async () => {
      await show(numbers({ overdue: 0 }));

      expect(lines('Overdue')).toEqual(['Overdue', 'Overdue: 0 orders', '0% of open orders']);
      expect(number()?.classList).not.toContain('late');
    });

    it('has no share when no order is open', async () => {
      await show(numbers({ open: noOpenOrders, overdue: 0 }));

      expect(lines('Overdue')).toEqual(['Overdue', 'Overdue: 0 orders', 'No open orders']);
    });
  });

  describe('the card Due this week', () => {
    it('links to the days of the week that the server sent', async () => {
      await show();

      expect(card('Due this week').link('Due this week: 3 orders').getAttribute('href')).toBe(
        `/work-orders?${openStatuses}&dueFrom=2026-04-13&dueTo=2026-04-19`,
      );
    });

    it('links the orders due today to that day', async () => {
      await show();

      expect(card('Due this week').link('1 due today').getAttribute('href')).toBe(
        `/work-orders?${openStatuses}&dueFrom=2026-04-15&dueTo=2026-04-15`,
      );
    });

    it('says when nothing is due today', async () => {
      await show(numbers({ dueThisWeek: { ...numbers().dueThisWeek, count: 1, dueToday: 0 } }));

      expect(lines('Due this week')).toEqual([
        'Due this week',
        'Due this week: 1 order',
        'None due today',
      ]);
      expect(addresses(card('Due this week'))).toHaveLength(1);
    });
  });

  describe('the card Done on time', () => {
    const bar = () => card('Done on time').root.querySelector<HTMLElement>('.meter span');

    it('shows the share with a bar and the two numbers, and is not a link', async () => {
      await show();

      expect(lines('Done on time')).toEqual(['Done on time', '82%', '9 of 11 orders']);
      expect(parseFloat(bar()?.style.width ?? '')).toBeCloseTo(81.8, 1);
      expect(addresses(card('Done on time'))).toEqual([]);
    });

    it('says one order and not one orders', async () => {
      await show(numbers({ doneOnTime: { onTime: 0, withDueDate: 1 } }));

      expect(lines('Done on time')).toEqual(['Done on time', '0%', '0 of 1 order']);
    });

    it('shows a dash when no completed order has a due date', async () => {
      await show(numbers({ doneOnTime: { onTime: 0, withDueDate: 0 } }));

      expect(lines('Done on time')).toEqual([
        'Done on time',
        '\u2013',
        'None with a due date this month',
      ]);
      expect(bar()).toBeNull();
    });
  });

  it('shows the open orders by status', async () => {
    await show();

    expect(page.link('In progress: 4 open orders').getAttribute('href')).toBe(
      '/work-orders?status=inProgress',
    );
  });

  it('shows a manager the weeks, the technicians and the orders that need attention', async () => {
    await show();

    expect(sections()).toEqual([
      'Open orders by status',
      'Completed per week',
      'Open orders per technician',
      'Needs attention',
    ]);
    expect(page.link('This week: 2 completed so far')).toBeTruthy();
    expect(page.link('Timo Berg: 6 open orders')).toBeTruthy();
    expect(page.link('WO-000123')).toBeTruthy();
    expect(page.text).toContain('3 days late');
  });

  it('shows a technician nothing about the other technicians', async () => {
    await showOwn();

    expect(sections()).toEqual(['Open orders by status', 'Completed per week', 'Needs attention']);
    expect(page.text).not.toContain('no technician yet');
  });

  it('keeps every part when there are no orders at all', async () => {
    await show(
      numbers({
        open: noOpenOrders,
        overdue: 0,
        dueThisWeek: { ...numbers().dueThisWeek, count: 0, dueToday: 0 },
        doneOnTime: { onTime: 0, withDueDate: 0 },
        completedThisMonth: 0,
        completedPerWeek: numbers().completedPerWeek.map((week) => ({ ...week, count: 0 })),
        openPerTechnician: [{ ...TIMO_ROW, count: 0 }],
        needsAttention: [],
      }),
    );

    expect(sections()).toHaveLength(4);
    expect(page.link('New: 0 open orders')).toBeTruthy();
    expect(page.link('This week: 0 completed so far')).toBeTruthy();
    expect(page.link('Timo Berg: 0 open orders')).toBeTruthy();
    expect(page.text).toContain('No order needs a technician.');
    expect(page.text).toContain('Nothing needs attention.');
    expect(page.text).not.toContain('NaN');
  });

  it('has one main heading and asks the server once', async () => {
    await show();

    expect(page.root.querySelectorAll('h1')).toHaveLength(1);
    TestBed.inject(HttpTestingController).expectNone(DASHBOARD_URL);
  });

  describe('when the request fails', () => {
    beforeEach(async () => {
      await open();
      fail(await nextRequestTo(DASHBOARD_URL), 500);
      await harness.fixture.whenStable();
    });

    it('says so and offers Retry', () => {
      expect(page.alerts()).toEqual(['The dashboard could not be loaded.']);
      expect(cardNames()).toEqual([]);
    });

    it('loads again after Retry', async () => {
      page.button('Retry').click();
      (await nextRequestTo(DASHBOARD_URL)).flush(numbers());
      await harness.fixture.whenStable();

      expect(page.alerts()).toEqual([]);
      expect(cardNames()).toHaveLength(4);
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
