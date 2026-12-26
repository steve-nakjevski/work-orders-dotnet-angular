import { TestBed } from '@angular/core/testing';
import { MatPaginatorHarness } from '@angular/material/paginator/testing';
import { MatSortHarness } from '@angular/material/sort/testing';
import { Router } from '@angular/router';
import { HttpHeaders } from '@angular/common/http';
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { answerToken, fail, nextRequestTo, ORDERS_URL, settle, technician } from '../testing/http';
import { BAKERY, ListPage, order, paged, provideListPage, TIMO } from '../testing/work-order-list';
import { ListAddress } from '../core/list-address';

describe('WorkOrderList', () => {
  let router: Router;
  let list: ListPage;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideListPage() });
    router = TestBed.inject(Router);
  });

  const sortOf = (label: string) =>
    Array.from(list.root.querySelectorAll('th'))
      .find((header) => header.textContent?.trim() === label)
      ?.getAttribute('aria-sort');

  describe('on a wide screen', () => {
    it('shows the table with open filters and no field for the sort', async () => {
      list = await ListPage.show();

      expect(list.root.querySelector('table')).not.toBeNull();
      expect(list.root.querySelector('.cards')).toBeNull();
      expect(list.root.querySelector('.sort')).toBeNull();
      expect(list.root.querySelector('details')?.open).toBe(true);
    });
  });

  describe('New order', () => {
    it('is a link to the form for a manager', async () => {
      list = await ListPage.show();

      expect(list.link('New order').getAttribute('href')).toBe('/work-orders/new');
    });

    it('is not there for a technician', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders', technician);

      expect(list.text).not.toContain('New order');
    });
  });

  describe('Export to Excel', () => {
    const EXPORT_URL = '/api/work-orders/export';
    const file = new Blob(['sheet']);
    let saved: { name: string; address: string }[];

    beforeEach(() => {
      saved = [];
      // A test has no downloads. This records the file the page hands to the browser.
      URL.createObjectURL = vi.fn(() => 'blob:export');
      URL.revokeObjectURL = vi.fn();
      vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
        this: HTMLAnchorElement,
      ) {
        if (this.download) {
          saved.push({ name: this.download, address: this.href });
        }
      });
    });

    afterEach(() => vi.restoreAllMocks());

    const exports = () =>
      TestBed.inject(HttpTestingController).match((request) => request.url === EXPORT_URL);

    async function answerFile(request: TestRequest, name: string): Promise<void> {
      request.flush(file, {
        headers: new HttpHeaders({ 'Content-Disposition': `attachment; filename=${name}` }),
      });
      await settle();
      await list.harness.fixture.whenStable();
    }

    async function refuse(request: TestRequest, status: number, body: object): Promise<void> {
      request.flush(new Blob([JSON.stringify(body)]), { status, statusText: 'Error' });
      await settle();
      await list.harness.fixture.whenStable();
    }

    it('is not there for a technician', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders', technician);

      expect(list.text).not.toContain('Export');
    });

    it('asks for the filters and the sort on the screen, without the page', async () => {
      list = await ListPage.show(
        paged([order()]),
        `/work-orders?status=new&status=assigned&technicianId=${TIMO}&overdue=true` +
          '&dueFrom=2026-05-04&dueTo=2026-05-10&search=pump&sort=dueDate&direction=asc' +
          '&page=2&pageSize=50',
      );

      list.button('Export to Excel').click();
      const request = await nextRequestTo(EXPORT_URL);

      const params = request.request.params;
      expect(params.keys().sort()).toEqual([
        'direction',
        'dueFrom',
        'dueTo',
        'overdue',
        'search',
        'sort',
        'status',
        'technicianId',
      ]);
      expect(params.getAll('status')).toEqual(['new', 'assigned']);
      expect(params.get('technicianId')).toBe(TIMO);
      expect(params.get('dueFrom')).toBe('2026-05-04');
      expect(params.get('dueTo')).toBe('2026-05-10');
      expect(params.get('sort')).toBe('dueDate');
      expect(request.request.responseType).toBe('blob');
      await answerFile(request, 'work-orders-2026-04-01.xlsx');
    });

    it('saves the file under the name the server gave it', async () => {
      list = await ListPage.show();

      list.button('Export to Excel').click();
      await answerFile(await nextRequestTo(EXPORT_URL), 'work-orders-2026-04-01.xlsx');

      expect(saved).toEqual([{ name: 'work-orders-2026-04-01.xlsx', address: 'blob:export' }]);
      expect(URL.createObjectURL).toHaveBeenCalledWith(file);
      expect(list.alerts()).toEqual([]);
    });

    it('does nothing on a second click while the first export runs', async () => {
      list = await ListPage.show();

      list.button('Export to Excel').click();
      const request = await nextRequestTo(EXPORT_URL);
      await list.harness.fixture.whenStable();

      expect(list.button('Exporting...').disabled).toBe(true);
      list.button('Exporting...').click();
      list.button('Exporting...').dispatchEvent(new Event('click'));
      await settle();
      expect(exports()).toEqual([]);

      await answerFile(request, 'work-orders-2026-04-01.xlsx');
      expect(saved).toHaveLength(1);
      expect(list.button('Export to Excel').disabled).toBe(false);
    });

    it('shows the message of the server for a list that is too long, and saves no file', async () => {
      list = await ListPage.show();

      list.button('Export to Excel').click();
      await refuse(await nextRequestTo(EXPORT_URL), 400, {
        code: 'request.invalid',
        detail: 'The export has more than 10,000 orders. Narrow the filters and try again.',
      });

      expect(list.alerts()).toEqual([
        'The export has more than 10,000 orders. Narrow the filters and try again.',
      ]);
      expect(saved).toEqual([]);
      expect(list.button('Export to Excel').disabled).toBe(false);
    });

    it('says that the export did not work on another failure, and can be tried again', async () => {
      list = await ListPage.show();

      list.button('Export to Excel').click();
      await refuse(await nextRequestTo(EXPORT_URL), 500, { detail: 'Something broke.' });

      expect(list.alerts()).toEqual(['The export did not work. Try again.']);
      expect(saved).toEqual([]);

      list.button('Export to Excel').click();
      const again = await nextRequestTo(EXPORT_URL);
      await list.harness.fixture.whenStable();
      expect(list.alerts()).toEqual([]);
      await answerFile(again, 'work-orders-2026-04-01.xlsx');
      expect(saved).toHaveLength(1);
    });

    it('takes the message away when a filter changes', async () => {
      list = await ListPage.show();
      list.button('Export to Excel').click();
      await refuse(await nextRequestTo(EXPORT_URL), 400, {
        code: 'request.invalid',
        detail: 'The export has more than 10,000 orders. Narrow the filters and try again.',
      });
      expect(list.alerts()).toHaveLength(1);

      await list.harness.navigateByUrl('/work-orders?status=closed');
      await list.answer(paged([order({ status: 'closed' })]));

      expect(list.alerts()).toEqual([]);
    });

    it('opens the login page when the login has ended, and saves no file', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');

      list.button('Export to Excel').click();
      await refuse(await nextRequestTo(EXPORT_URL), 401, { code: 'auth.not_logged_in' });

      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew');
      expect(saved).toEqual([]);
      answerToken();
    });
  });

  describe('loading', () => {
    it('says that it loads until the answer is there', async () => {
      list = await ListPage.open();

      expect(list.root.querySelector('h1')?.textContent).toBe('Work orders');
      expect(list.messages()).toEqual(['Loading...']);
      expect(list.root.querySelector('app-loading .table')).not.toBeNull();

      await list.answer(paged([order()]));

      expect(list.messages()).toEqual([]);
      expect(list.rows()).toHaveLength(1);
    });

    it('sends a plain request for a plain address', async () => {
      list = await ListPage.open();

      expect((await nextRequestTo(ORDERS_URL)).request.params.keys()).toEqual([]);
    });

    it('sends the filters, the sort and the page of the address', async () => {
      list = await ListPage.open(
        `/work-orders?status=new&status=assigned&priority=urgent&technicianId=${TIMO}` +
          `&customerId=${BAKERY}&overdue=true&createdFrom=2026-03-01&createdTo=2026-03-31` +
          '&completedFrom=2026-04-01&completedTo=2026-04-30&dueFrom=2026-05-04&dueTo=2026-05-10' +
          '&search=pump&sort=dueDate&direction=asc&page=2&pageSize=50',
      );

      const params = (await nextRequestTo(ORDERS_URL)).request.params;
      expect(params.getAll('status')).toEqual(['new', 'assigned']);
      expect(params.get('priority')).toBe('urgent');
      expect(params.get('technicianId')).toBe(TIMO);
      expect(params.get('customerId')).toBe(BAKERY);
      expect(params.get('overdue')).toBe('true');
      expect(params.get('createdFrom')).toBe('2026-03-01');
      expect(params.get('createdTo')).toBe('2026-03-31');
      expect(params.get('completedFrom')).toBe('2026-04-01');
      expect(params.get('completedTo')).toBe('2026-04-30');
      expect(params.get('dueFrom')).toBe('2026-05-04');
      expect(params.get('dueTo')).toBe('2026-05-10');
      expect(params.get('search')).toBe('pump');
      expect(params.get('sort')).toBe('dueDate');
      expect(params.get('direction')).toBe('asc');
      expect(params.get('page')).toBe('2');
      expect(params.get('pageSize')).toBe('50');
    });

    it('does not send values the API would refuse', async () => {
      list = await ListPage.open(
        '/work-orders?status=lost&priority=highest&page=0&createdFrom=yesterday&dueTo=tomorrow',
      );

      expect((await nextRequestTo(ORDERS_URL)).request.params.keys()).toEqual([]);
    });

    it('drops the request that is under way when the address changes', async () => {
      list = await ListPage.open('/work-orders?status=new');
      const first = await nextRequestTo(ORDERS_URL);

      await list.harness.navigateByUrl('/work-orders?status=closed');
      const second = await nextRequestTo(ORDERS_URL);

      expect(first.cancelled).toBe(true);
      expect(second.request.params.get('status')).toBe('closed');
    });
  });

  describe('rows', () => {
    it('shows the columns of an order', async () => {
      list = await ListPage.show(paged([order()]));

      const headers = Array.from(list.root.querySelectorAll('th')).map((header) =>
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
      expect(list.rows()).toEqual([
        [
          'WO-000123',
          'Washing machine does not drain',
          'Bakery Sommer',
          'TBTimo Berg',
          'High',
          'In progress',
          'Mar 29',
          'Mar 10',
        ],
      ]);
    });

    it('hides the initials of the technician from a screen reader', async () => {
      list = await ListPage.show();

      const initials = list.root.querySelector('td app-technician-name .initials');
      expect(initials?.textContent).toBe('TB');
      expect(initials?.getAttribute('aria-hidden')).toBe('true');
    });

    it('shows the year of a date that is not in the year of the server', async () => {
      list = await ListPage.show(
        paged([order({ dueDate: '2027-01-05', createdAt: '2025-12-30T09:00:00Z' })]),
      );

      expect(list.rows()[0].slice(6)).toEqual(['Jan 5, 2027', 'Dec 30, 2025']);
    });

    it('takes the year from the day of the server, not from the clock', async () => {
      list = await ListPage.show(paged([order()], { today: '2027-01-02' }));

      expect(list.rows()[0].slice(6)).toEqual(['Mar 29, 2026', 'Mar 10, 2026']);
    });

    it('links the number to the details of the order', async () => {
      list = await ListPage.show(paged([order()]));

      expect(list.link('WO-000123').getAttribute('href')).toBe(`/work-orders/${order().id}`);
    });

    it('remembers its filters for the way back from an order', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new&page=2');

      expect(TestBed.inject(ListAddress).of('workOrders')).toEqual({ status: ['new'], page: '2' });
    });

    it('has no technician column for a technician, who only sees their own orders', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders', technician);

      const headers = Array.from(list.root.querySelectorAll('th')).map((header) =>
        header.textContent?.trim(),
      );
      expect(headers).not.toContain('Technician');
      expect(list.rows()[0]).toEqual([
        'WO-000123',
        'Washing machine does not drain',
        'Bakery Sommer',
        'High',
        'In progress',
        'Mar 29',
        'Mar 10',
      ]);
    });

    it('says when an order has no technician and leaves a missing due date empty', async () => {
      list = await ListPage.show(
        paged([order({ technicianId: null, technicianName: null, dueDate: null })]),
      );

      expect(list.rows()[0][3]).toBe('Not assigned');
      expect(list.rows()[0][6]).toBe('');
    });

    it('says in red how many days an order is late', async () => {
      list = await ListPage.show(
        paged([
          order({ dueDate: '2026-03-17', isOverdue: true }),
          order({ id: 'b', dueDate: '2026-03-19', isOverdue: true }),
        ]),
      );

      expect(list.rows()[0][6]).toBe('Mar 17 3 days late');
      expect(list.rows()[1][6]).toBe('Mar 19 1 day late');
      expect(list.root.querySelectorAll('td .overdue')).toHaveLength(2);
    });

    it('says in amber that an order is due today or tomorrow', async () => {
      list = await ListPage.show(
        paged([
          order({ dueDate: '2026-03-20', isDueSoon: true }),
          order({ id: 'b', dueDate: '2026-03-21', isDueSoon: true }),
        ]),
      );

      expect(list.rows()[0][6]).toBe('Mar 20 Due today');
      expect(list.rows()[1][6]).toBe('Mar 21 Due tomorrow');
      expect(list.root.querySelectorAll('td .due-soon')).toHaveLength(2);
      expect(list.root.querySelector('td .overdue')).toBeNull();
    });

    it('takes late and due soon from the server, not from the due date', async () => {
      list = await ListPage.show(
        paged([
          order({ status: 'completed', dueDate: '2026-03-17' }),
          order({ id: 'b', status: 'completed', dueDate: '2026-03-20' }),
          order({ id: 'c', dueDate: '2026-03-25' }),
        ]),
      );

      expect(list.rows().map((row) => row[6])).toEqual(['Mar 17', 'Mar 20', 'Mar 25']);
    });

    it('shows the status as a label with text', async () => {
      list = await ListPage.show(paged([order({ status: 'waitingForParts' })]));

      const label = list.root.querySelector('td app-status-label');
      expect(label?.textContent?.trim()).toBe('Waiting for parts');
      expect(label?.classList).toContain('waitingForParts');
    });
  });

  describe('without rows', () => {
    it('says that there are no orders yet and offers a new one to a manager', async () => {
      list = await ListPage.show(paged([]));

      expect(list.messages()).toEqual(['There are no work orders yet.']);
      expect(list.empty().link('New order').getAttribute('href')).toBe('/work-orders/new');
      expect(list.root.querySelector('table')).toBeNull();
    });

    it('tells a technician that no order is assigned, without a button', async () => {
      list = await ListPage.show(paged([]), '/work-orders', technician);

      expect(list.messages()).toEqual(['No work orders are assigned to you yet.']);
      expect(list.empty().root.querySelector('a, button')).toBeNull();
    });

    describe('when a filter is set', () => {
      beforeEach(async () => {
        list = await ListPage.show(paged([]), '/work-orders?status=closed&sort=dueDate');
      });

      it('says that no order matches and offers to clear the filters', async () => {
        expect(list.messages()).toEqual(['No work orders match these filters.']);

        list.empty().button('Clear filters').click();
        await list.answer();

        expect(router.url).toBe('/work-orders?sort=dueDate');
        expect(list.rows()).toHaveLength(1);
      });

      it('moves the focus to the heading at the click, because the button goes away', async () => {
        const button = list.empty().button('Clear filters');
        button.focus();
        button.click();

        expect(document.activeElement).toBe(list.root.querySelector('h1'));
        await list.answer();
      });

      it('keeps its sentence until the next answer is there', async () => {
        list.empty().button('Clear filters').click();
        await settle();

        expect(list.messages()).toEqual(['No work orders match these filters.']);

        await list.answer(paged([]));

        expect(list.messages()).toEqual(['There are no work orders yet.']);
      });
    });
  });

  describe('a page after the last one', () => {
    beforeEach(async () => {
      list = await ListPage.show(
        paged([], { page: 9, total: 30 }),
        '/work-orders?status=new&page=9',
      );
    });

    it('says so and does not claim that there are no orders', () => {
      expect(list.messages()).toEqual([
        'Page 9 does not exist. The list has 30 orders on 2 pages.',
      ]);
      expect(list.text).not.toContain('No work orders');
      expect(list.text).not.toContain('no work orders');
    });

    it('offers the first page and keeps the filters', async () => {
      list.button('Go to the first page').click();
      const request = await nextRequestTo(ORDERS_URL);

      expect(router.url).toBe('/work-orders?status=new');
      expect(request.request.params.get('page')).toBeNull();
    });
  });

  describe('when the request fails', () => {
    beforeEach(async () => {
      list = await ListPage.open('/work-orders?status=new');
      fail(await nextRequestTo(ORDERS_URL), 500);
      await list.harness.fixture.whenStable();
    });

    it('says so and offers Retry', () => {
      expect(list.alerts()).toEqual(['The work orders could not be loaded.']);
      expect(list.button('Retry')).toBeTruthy();
      expect(list.root.querySelector('table')).toBeNull();
    });

    it('loads again with the same filters after Retry', async () => {
      list.button('Retry').click();
      const again = await nextRequestTo(ORDERS_URL);

      expect(list.alerts()).toEqual([]);
      expect(again.request.params.get('status')).toBe('new');

      again.flush(paged([order()]));
      await list.harness.fixture.whenStable();
      expect(list.rows()).toHaveLength(1);
    });

    it('shows the message again when Retry fails too', async () => {
      list.button('Retry').click();
      fail(await nextRequestTo(ORDERS_URL), 500);
      await list.harness.fixture.whenStable();

      expect(list.alerts()).toEqual(['The work orders could not be loaded.']);
    });

    it('loads again when a filter changes', async () => {
      await list.harness.navigateByUrl('/work-orders?status=closed');
      await list.answer(paged([order({ status: 'closed' })]));

      expect(list.alerts()).toEqual([]);
      expect(list.rows()).toHaveLength(1);
    });
  });

  describe('when the login has ended', () => {
    it('opens the login page and keeps the filtered list as the way back', async () => {
      list = await ListPage.open('/work-orders?status=new&page=2');

      fail(await nextRequestTo(ORDERS_URL), 401, { code: 'auth.not_logged_in' });
      await settle();

      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders%3Fstatus%3Dnew%26page%3D2');
      answerToken();
    });
  });

  describe('sorting', () => {
    it('marks the column of the address', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?sort=priority&direction=asc');

      expect(sortOf('Priority')).toBe('ascending');
      expect(sortOf('Number')).toBe('none');
    });

    it('marks the newest number first for a plain address', async () => {
      list = await ListPage.show(paged([order()]));

      expect(sortOf('Number')).toBe('descending');
    });

    it('writes a click on a header to the address and starts at the first page', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new&page=3');
      const sort = await list.loader.getHarness(MatSortHarness);
      const [dueDate] = await sort.getSortHeaders({ label: 'Due date' });

      await list.reloadAfter(dueDate.click());
      expect(router.url).toBe('/work-orders?status=new&sort=dueDate&direction=asc');

      await list.reloadAfter(dueDate.click());
      expect(router.url).toBe('/work-orders?status=new&sort=dueDate');
    });

    it('offers a sort on number, priority, due date and created date only', async () => {
      list = await ListPage.show(paged([order()]));
      const sort = await list.loader.getHarness(MatSortHarness);

      const labels = await Promise.all(
        (await sort.getSortHeaders()).map((header) => header.getLabel()),
      );
      expect(labels).toEqual(['Number', 'Priority', 'Due date', 'Created']);
    });
  });

  describe('paging', () => {
    it('shows where the page is in the whole list', async () => {
      list = await ListPage.show(
        paged([order()], { page: 2, pageSize: 25, total: 60 }),
        '/work-orders?page=2',
      );
      const paginator = await list.loader.getHarness(MatPaginatorHarness);

      expect(await paginator.getRangeLabel()).toBe('26 – 50 of 60');
      expect(await paginator.getPageSize()).toBe(25);
    });

    it('writes the next page to the address', async () => {
      list = await ListPage.show(paged([order()], { total: 60 }), '/work-orders?status=new');
      const paginator = await list.loader.getHarness(MatPaginatorHarness);

      await list.reloadAfter(paginator.goToNextPage());

      expect(router.url).toBe('/work-orders?status=new&page=2');
    });

    it('starts at the first page again when the page size changes', async () => {
      list = await ListPage.show(paged([order()], { page: 2, total: 60 }), '/work-orders?page=2');
      const paginator = await list.loader.getHarness(MatPaginatorHarness);

      await list.reloadAfter(paginator.setPageSize(50));

      expect(router.url).toBe('/work-orders?pageSize=50');
    });
  });
});
