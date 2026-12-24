import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatPaginatorHarness } from '@angular/material/paginator/testing';
import { MatSortHarness } from '@angular/material/sort/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import {
  answerToken,
  BlankPage,
  fail,
  manager,
  nextRequestTo,
  ORDERS_URL,
  settle,
  startLoggedIn,
} from '../testing/http';
import { Page } from '../testing/page';
import { Paged, WorkOrderListItem } from './work-order.model';
import { WorkOrderList } from './work-order-list';

const TECHNICIAN = '0b6f4c1e-2a3d-4e5f-8a9b-0c1d2e3f4a5b';
const CUSTOMER = '7d1e2f3a-4b5c-4d6e-9f8a-1b2c3d4e5f6a';

const order = (changes: Partial<WorkOrderListItem> = {}): WorkOrderListItem => ({
  id: '5c1f0a9e-8d7c-4b6a-9f5e-4d3c2b1a0f9e',
  number: 'WO-000123',
  title: 'Washing machine does not drain',
  customerId: CUSTOMER,
  customerName: 'Bakery Sommer',
  technicianId: TECHNICIAN,
  technicianName: 'Timo Berg',
  priority: 'high',
  status: 'inProgress',
  dueDate: '2026-03-29',
  isOverdue: false,
  createdAt: '2026-03-10T09:00:00Z',
  completedAt: null,
  ...changes,
});

const paged = (
  items: WorkOrderListItem[],
  changes: Partial<Paged<WorkOrderListItem>> = {},
): Paged<WorkOrderListItem> => ({ items, page: 1, pageSize: 25, total: items.length, ...changes });

describe('WorkOrderList', () => {
  let router: Router;
  let harness: RouterTestingHarness;
  let loader: HarnessLoader;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'work-orders', component: WorkOrderList },
        ]),
      ],
    });
    router = TestBed.inject(Router);
  });

  async function open(url = '/work-orders', user: object = manager): Promise<void> {
    await startLoggedIn(user);
    harness = await RouterTestingHarness.create(url);
    loader = TestbedHarnessEnvironment.loader(harness.fixture);
    page = new Page(harness.fixture);
  }

  async function answer(result: Paged<WorkOrderListItem>): Promise<void> {
    (await nextRequestTo(ORDERS_URL)).flush(result);
    await harness.fixture.whenStable();
  }

  /** Opens the list and answers its first request. */
  async function show(result: Paged<WorkOrderListItem>, url = '/work-orders'): Promise<void> {
    await open(url);
    await answer(result);
  }

  /**
   * A harness only returns when the page is at rest, and it is not while a request is open.
   * So the request that an action starts is answered before the action is awaited.
   */
  async function reloadAfter(action: Promise<unknown>): Promise<TestRequest> {
    const request = await nextRequestTo(ORDERS_URL);
    request.flush(paged([order()]));
    await action;
    return request;
  }

  const rows = () =>
    Array.from(page.root.querySelectorAll('tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('td')).map((cell) =>
        (cell.textContent ?? '').replace(/\s+/g, ' ').trim(),
      ),
    );
  const statuses = () =>
    Array.from(page.root.querySelectorAll('.message[role="status"], .message [role="status"]')).map(
      (item) => (item.textContent ?? '').replace(/\s+/g, ' ').trim(),
    );
  const sortOf = (label: string) =>
    Array.from(page.root.querySelectorAll('th'))
      .find((header) => header.textContent?.trim() === label)
      ?.getAttribute('aria-sort');

  describe('loading', () => {
    it('says that it loads until the answer is there', async () => {
      await open();

      expect(page.root.querySelector('h1')?.textContent).toBe('Work orders');
      expect(statuses()).toEqual(['Loading...']);

      await answer(paged([order()]));

      expect(statuses()).toEqual([]);
      expect(rows()).toHaveLength(1);
    });

    it('sends a plain request for a plain address', async () => {
      await open();

      expect((await nextRequestTo(ORDERS_URL)).request.params.keys()).toEqual([]);
    });

    it('sends the filters, the sort and the page of the address', async () => {
      await open(
        `/work-orders?status=new&status=assigned&priority=urgent&technicianId=${TECHNICIAN}` +
          `&customerId=${CUSTOMER}&overdue=true&createdFrom=2026-03-01&createdTo=2026-03-31` +
          '&completedFrom=2026-04-01&completedTo=2026-04-30&search=pump&sort=dueDate' +
          '&direction=asc&page=2&pageSize=50',
      );

      const params = (await nextRequestTo(ORDERS_URL)).request.params;
      expect(params.getAll('status')).toEqual(['new', 'assigned']);
      expect(params.get('priority')).toBe('urgent');
      expect(params.get('technicianId')).toBe(TECHNICIAN);
      expect(params.get('customerId')).toBe(CUSTOMER);
      expect(params.get('overdue')).toBe('true');
      expect(params.get('createdFrom')).toBe('2026-03-01');
      expect(params.get('createdTo')).toBe('2026-03-31');
      expect(params.get('completedFrom')).toBe('2026-04-01');
      expect(params.get('completedTo')).toBe('2026-04-30');
      expect(params.get('search')).toBe('pump');
      expect(params.get('sort')).toBe('dueDate');
      expect(params.get('direction')).toBe('asc');
      expect(params.get('page')).toBe('2');
      expect(params.get('pageSize')).toBe('50');
    });

    it('does not send values the API would refuse', async () => {
      await open('/work-orders?status=lost&priority=highest&page=0&createdFrom=yesterday');

      expect((await nextRequestTo(ORDERS_URL)).request.params.keys()).toEqual([]);
    });

    it('drops the request that is under way when the address changes', async () => {
      await open('/work-orders?status=new');
      const first = await nextRequestTo(ORDERS_URL);

      await harness.navigateByUrl('/work-orders?status=closed');
      const second = await nextRequestTo(ORDERS_URL);

      expect(first.cancelled).toBe(true);
      expect(second.request.params.get('status')).toBe('closed');
    });
  });

  describe('rows', () => {
    it('shows the columns of an order', async () => {
      await show(paged([order()]));

      const headers = Array.from(page.root.querySelectorAll('th')).map((header) =>
        header.textContent?.trim(),
      );
      expect(headers).toEqual([
        'Number',
        'Title',
        'Customer',
        'Technician',
        'Priority',
        'Status',
        'Due date',
        'Created',
      ]);
      expect(rows()).toEqual([
        [
          'WO-000123',
          'Washing machine does not drain',
          'Bakery Sommer',
          'Timo Berg',
          'High',
          'In progress',
          'Mar 29, 2026',
          'Mar 10, 2026',
        ],
      ]);
    });

    it('shows the number as plain text until the details page exists', async () => {
      await show(paged([order()]));

      expect(page.root.querySelector('table a')).toBeNull();
    });

    it('says when an order has no technician and leaves a missing due date empty', async () => {
      await show(paged([order({ technicianId: null, technicianName: null, dueDate: null })]));

      expect(rows()[0][3]).toBe('Not assigned');
      expect(rows()[0][6]).toBe('');
    });

    it('takes the overdue label from the server, not from the due date', async () => {
      await show(
        paged([
          order({ number: 'WO-000002', dueDate: '2999-01-01', isOverdue: true }),
          order({ number: 'WO-000001', dueDate: '2001-01-01', isOverdue: false }),
        ]),
      );

      expect(rows()[0][6]).toBe('Jan 1, 2999 Overdue');
      expect(rows()[1][6]).toBe('Jan 1, 2001');
    });

    it('shows the status as a label with text', async () => {
      await show(paged([order({ status: 'waitingForParts' })]));

      const label = page.root.querySelector('td app-status-label');
      expect(label?.textContent?.trim()).toBe('Waiting for parts');
      expect(label?.classList).toContain('waitingForParts');
    });
  });

  describe('without rows', () => {
    it('says that there are no orders yet when no filter is set', async () => {
      await show(paged([]));

      expect(statuses()).toEqual(['There are no work orders yet.']);
      expect(page.root.querySelector('table')).toBeNull();
    });

    it('says that no order matches when a filter is set', async () => {
      await show(paged([]), '/work-orders?status=closed');

      expect(statuses()).toEqual(['No work orders match these filters.']);
    });
  });

  describe('a page after the last one', () => {
    beforeEach(async () => {
      await show(paged([], { page: 9, total: 30 }), '/work-orders?status=new&page=9');
    });

    it('says so and does not claim that there are no orders', () => {
      expect(statuses()).toEqual(['Page 9 does not exist. The list has 30 orders on 2 pages.']);
      expect(page.text).not.toContain('No work orders');
      expect(page.text).not.toContain('no work orders');
    });

    it('offers the first page and keeps the filters', async () => {
      page.button('Go to the first page').click();
      const request = await nextRequestTo(ORDERS_URL);

      expect(router.url).toBe('/work-orders?status=new');
      expect(request.request.params.get('page')).toBeNull();
    });
  });

  describe('when the request fails', () => {
    beforeEach(async () => {
      await open('/work-orders?status=new');
      fail(await nextRequestTo(ORDERS_URL), 500);
      await harness.fixture.whenStable();
    });

    it('says so and offers Retry', () => {
      expect(page.alerts()).toEqual(['The work orders could not be loaded.']);
      expect(page.button('Retry')).toBeTruthy();
      expect(page.root.querySelector('table')).toBeNull();
    });

    it('loads again with the same filters after Retry', async () => {
      page.button('Retry').click();
      const again = await nextRequestTo(ORDERS_URL);

      expect(page.alerts()).toEqual([]);
      expect(again.request.params.get('status')).toBe('new');

      again.flush(paged([order()]));
      await harness.fixture.whenStable();
      expect(rows()).toHaveLength(1);
    });

    it('shows the message again when Retry fails too', async () => {
      page.button('Retry').click();
      fail(await nextRequestTo(ORDERS_URL), 500);
      await harness.fixture.whenStable();

      expect(page.alerts()).toEqual(['The work orders could not be loaded.']);
    });

    it('loads again when a filter changes', async () => {
      await harness.navigateByUrl('/work-orders?status=closed');
      await answer(paged([order({ status: 'closed' })]));

      expect(page.alerts()).toEqual([]);
      expect(rows()).toHaveLength(1);
    });
  });

  describe('when the login has ended', () => {
    it('opens the login page and keeps the filtered list as the way back', async () => {
      await open('/work-orders?status=new&page=2');

      fail(await nextRequestTo(ORDERS_URL), 401, { code: 'auth.not_logged_in' });
      await settle();

      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew%26page%3D2');
      answerToken();
    });
  });

  describe('sorting', () => {
    it('marks the column of the address', async () => {
      await show(paged([order()]), '/work-orders?sort=priority&direction=asc');

      expect(sortOf('Priority')).toBe('ascending');
      expect(sortOf('Number')).toBe('none');
    });

    it('marks the newest number first for a plain address', async () => {
      await show(paged([order()]));

      expect(sortOf('Number')).toBe('descending');
    });

    it('writes a click on a header to the address and starts at the first page', async () => {
      await show(paged([order()]), '/work-orders?status=new&page=3');
      const sort = await loader.getHarness(MatSortHarness);
      const [dueDate] = await sort.getSortHeaders({ label: 'Due date' });

      await reloadAfter(dueDate.click());
      expect(router.url).toBe('/work-orders?status=new&sort=dueDate&direction=asc');

      await reloadAfter(dueDate.click());
      expect(router.url).toBe('/work-orders?status=new&sort=dueDate');
    });

    it('offers a sort on number, priority, due date and created date only', async () => {
      await show(paged([order()]));
      const sort = await loader.getHarness(MatSortHarness);

      const labels = await Promise.all(
        (await sort.getSortHeaders()).map((header) => header.getLabel()),
      );
      expect(labels).toEqual(['Number', 'Priority', 'Due date', 'Created']);
    });
  });

  describe('paging', () => {
    it('shows where the page is in the whole list', async () => {
      await show(paged([order()], { page: 2, pageSize: 25, total: 60 }), '/work-orders?page=2');
      const paginator = await loader.getHarness(MatPaginatorHarness);

      expect(await paginator.getRangeLabel()).toBe('26 – 50 of 60');
      expect(await paginator.getPageSize()).toBe(25);
    });

    it('writes the next page to the address', async () => {
      await show(paged([order()], { total: 60 }), '/work-orders?status=new');
      const paginator = await loader.getHarness(MatPaginatorHarness);

      await reloadAfter(paginator.goToNextPage());

      expect(router.url).toBe('/work-orders?status=new&page=2');
    });

    it('starts at the first page again when the page size changes', async () => {
      await show(paged([order()], { page: 2, total: 60 }), '/work-orders?page=2');
      const paginator = await loader.getHarness(MatPaginatorHarness);

      await reloadAfter(paginator.setPageSize(50));

      expect(router.url).toBe('/work-orders?pageSize=50');
    });
  });
});
