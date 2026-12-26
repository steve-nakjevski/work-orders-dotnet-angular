import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatPaginatorHarness } from '@angular/material/paginator/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { ListAddress } from '../core/list-address';
import { Paged } from '../core/paged.model';
import { customers, hotel, HOTEL } from '../testing/customers';
import {
  BlankPage,
  CUSTOMERS_URL,
  fail,
  nextRequestTo,
  settle,
  startLoggedIn,
} from '../testing/http';
import { Page } from '../testing/page';
import { bakery, BAKERY } from '../testing/work-order-list';
import { Customer } from './customer.model';
import { CustomerList } from './customer-list';

const ARCHIVE_URL = `${CUSTOMERS_URL}/${BAKERY}/archive`;
const mill: Customer = { ...bakery, id: HOTEL, name: 'Old Mill Cafe', isArchived: true };

/** A little longer than the pause the search box waits for. */
const pause = () => new Promise<void>((resolve) => setTimeout(resolve, 350));

/** The customers page in a test. It opens through the router, because its filters live in the address. */
class CustomersPage extends Page {
  readonly loader: HarnessLoader;
  readonly dialog: Page;

  private constructor(readonly harness: RouterTestingHarness) {
    super(harness.fixture);
    this.loader = TestbedHarnessEnvironment.loader(harness.fixture);
    this.dialog = new Page(harness.fixture, () => document.querySelector('mat-dialog-container'));
  }

  /** Opens the page and leaves its request for customers open. */
  static async open(url = '/customers'): Promise<CustomersPage> {
    await startLoggedIn();
    TestBed.inject(Router).setUpLocationChangeListener();
    return new CustomersPage(await RouterTestingHarness.create(url));
  }

  static async show(result = customers(), url = '/customers'): Promise<CustomersPage> {
    const page = await CustomersPage.open(url);
    await page.answer(result);
    return page;
  }

  async answer(result: Paged<Customer> = customers()): Promise<TestRequest> {
    const request = await nextRequestTo(CUSTOMERS_URL);
    request.flush(result);
    await this.rest();
    return request;
  }

  async rest(): Promise<void> {
    await settle();
    await this.harness.fixture.whenStable();
  }

  /** A click that starts a request. The page is not at rest until the answer is there. */
  async press(button: HTMLElement): Promise<void> {
    button.click();
    await settle();
  }

  /** The name and the contact details of each customer. */
  rows(): string[][] {
    return Array.from(this.root.querySelectorAll('.customers > li')).map((row) =>
      Array.from(row.querySelectorAll('.name, .contact > span')).map((part) =>
        (part.textContent ?? '').replace(/\s+/g, ' ').trim(),
      ),
    );
  }

  /** The links and buttons of the customer with this name. */
  actions(name: string): Record<string, HTMLElement> {
    const row = Array.from(this.root.querySelectorAll<HTMLElement>('.customers > li')).find(
      (item) => item.querySelector('.name')?.textContent?.includes(name),
    );
    const found: Record<string, HTMLElement> = {};
    for (const item of Array.from(row?.querySelectorAll<HTMLElement>('a, button') ?? [])) {
      found[item.textContent?.trim() ?? ''] = item;
    }
    return found;
  }

  messages(): string[] {
    return Array.from(
      this.root.querySelectorAll(
        '.message [role="status"], app-loading [role="status"], app-empty [role="status"]',
      ),
    ).map((item) => (item.textContent ?? '').replace(/\s+/g, ' ').trim());
  }

  /** The picture, the sentence and the button of a list without customers. */
  empty(): Page {
    return new Page(this.harness.fixture, () => this.root.querySelector('app-empty'));
  }

  get archived(): HTMLInputElement {
    const box = this.root.querySelector<HTMLInputElement>('mat-checkbox input');
    if (!box) {
      throw new Error('No checkbox');
    }
    return box;
  }
}

describe('CustomerList', () => {
  let http: HttpTestingController;
  let router: Router;
  let page: CustomersPage;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'customers', component: CustomerList },
          { path: 'work-orders', component: BlankPage },
        ]),
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  describe('loading', () => {
    it('says that it loads until the answer is there', async () => {
      page = await CustomersPage.open();

      expect(page.root.querySelector('h1')?.textContent).toBe('Customers');
      expect(page.messages()).toEqual(['Loading...']);
      expect(page.root.querySelector('app-loading .row.two')).not.toBeNull();

      await page.answer();

      expect(page.messages()).toEqual([]);
      expect(page.rows()).toHaveLength(2);
    });

    it('remembers its search and page for the way back from a customer', async () => {
      page = await CustomersPage.open('/customers?search=bak&page=2');
      await page.answer();

      expect(TestBed.inject(ListAddress).of('customers')).toEqual({ search: 'bak', page: '2' });
    });

    it('sends a plain request for a plain address', async () => {
      page = await CustomersPage.open();

      const request = await page.answer();

      expect(request.request.params.keys()).toEqual([]);
    });

    it('sends the search, the archived choice and the page of the address', async () => {
      page = await CustomersPage.open(
        '/customers?search=bak&includeArchived=true&page=2&pageSize=10',
      );

      const { params } = (await page.answer()).request;

      expect(params.get('search')).toBe('bak');
      expect(params.get('includeArchived')).toBe('true');
      expect(params.get('page')).toBe('2');
      expect(params.get('pageSize')).toBe('10');
    });

    it('does not send values the API would refuse', async () => {
      page = await CustomersPage.open('/customers?page=0&pageSize=7&includeArchived=yes');

      const request = await page.answer();

      expect(request.request.params.keys()).toEqual([]);
    });
  });

  describe('rows', () => {
    it('shows the name and the contact details, and leaves out what a customer does not have', async () => {
      page = await CustomersPage.show();

      expect(page.rows()).toEqual([
        ['Bakery Sommer', '030 555 01 01'],
        [
          'Hotel Lindenhof',
          '030 555 02 02',
          'service@hotel-lindenhof.example.com',
          'Lindenweg 4, Berlin',
        ],
      ]);
    });

    it('lets a long email break after the @ and at a dot', async () => {
      page = await CustomersPage.show();

      const parts = Array.from(page.root.querySelectorAll('.contact span span, .contact wbr')).map(
        (part) => (part.tagName === 'WBR' ? '|' : part.textContent),
      );

      expect(parts.join('')).toBe('service@|hotel-lindenhof|.example|.com|');
    });

    it('links to the form and to the orders of the customer', async () => {
      page = await CustomersPage.show();

      const { Edit, Orders } = page.actions('Hotel Lindenhof');

      expect(Edit.getAttribute('href')).toBe(`/customers/${HOTEL}/edit`);
      expect(Edit.getAttribute('aria-label')).toBe('Edit Hotel Lindenhof');
      expect(Orders.getAttribute('href')).toBe(`/work-orders?customerId=${HOTEL}`);
      expect(Orders.getAttribute('aria-label')).toBe('Orders of Hotel Lindenhof');
    });

    it('links to the form for a new customer', async () => {
      page = await CustomersPage.show();

      expect(page.link('New customer').getAttribute('href')).toBe('/customers/new');
    });

    it('marks an archived customer and does not offer to archive it again', async () => {
      page = await CustomersPage.show(customers([bakery, mill]), '/customers?includeArchived=true');

      expect(page.rows()[1][0]).toBe('Old Mill Cafe (archived)');
      expect(Object.keys(page.actions('Old Mill Cafe'))).toEqual(['Edit', 'Orders']);
      expect(Object.keys(page.actions('Bakery Sommer'))).toEqual(['Edit', 'Orders', 'Archive']);
    });
  });

  describe('without rows', () => {
    it('says that there are no customers yet and offers a new one', async () => {
      page = await CustomersPage.show(customers([]), '/customers?includeArchived=true');

      expect(page.messages()).toEqual(['There are no customers yet.']);
      expect(page.empty().link('New customer').getAttribute('href')).toBe('/customers/new');
    });

    it('says that there are no active customers and offers the archived ones', async () => {
      page = await CustomersPage.show(customers([]));

      expect(page.messages()).toEqual(['There are no active customers.']);

      await page.press(page.empty().button('Show archived'));

      expect(document.activeElement).toBe(page.root.querySelector('h1'));
      expect(page.messages()).toEqual(['There are no active customers.']);

      await page.answer(customers([mill]));

      expect(router.url).toBe('/customers?includeArchived=true');
      expect(page.rows()).toHaveLength(1);
    });

    it('says that no customer matches a search and offers to clear it', async () => {
      page = await CustomersPage.show(customers([]), '/customers?search=zzz');

      expect(page.messages()).toEqual(['No customers match this search.']);

      await page.press(page.empty().button('Clear search'));

      expect(document.activeElement).toBe(page.root.querySelector('h1'));
      expect(page.messages()).toEqual(['No customers match this search.']);

      await page.answer();

      expect(router.url).toBe('/customers');
      expect(page.input('Search by name').value).toBe('');
      expect(page.rows()).toHaveLength(2);
    });

    it('says that a page after the last one does not exist and offers the first page', async () => {
      page = await CustomersPage.show(
        customers([], { page: 9, total: 30 }),
        '/customers?search=a&page=9',
      );

      expect(page.messages()).toEqual([
        'Page 9 does not exist. The list has 30 customers on 2 pages.',
      ]);

      await page.press(page.button('Go to the first page'));
      await page.answer();

      expect(router.url).toBe('/customers?search=a');
    });
  });

  describe('when the request fails', () => {
    beforeEach(async () => {
      page = await CustomersPage.open('/customers?search=bak');
      fail(await nextRequestTo(CUSTOMERS_URL), 500);
      await page.rest();
    });

    it('says so and offers Retry', () => {
      expect(page.alerts()).toEqual(['The customers could not be loaded.']);
      expect(page.rows()).toEqual([]);
    });

    it('loads again with the same search after Retry', async () => {
      await page.press(page.button('Retry'));
      const request = await page.answer();

      expect(request.request.params.get('search')).toBe('bak');
      expect(page.alerts()).toEqual([]);
      expect(page.rows()).toHaveLength(2);
    });
  });

  describe('search', () => {
    it('shows the text of the address in the box', async () => {
      page = await CustomersPage.show(customers(), '/customers?search=bak');

      expect(page.input('Search by name').value).toBe('bak');
    });

    it('writes the text to the address after a pause and starts at the first page', async () => {
      page = await CustomersPage.show(customers(), '/customers?page=2&includeArchived=true');

      page.enter('Search by name', 'hot');
      await settle();
      expect(router.url).toBe('/customers?page=2&includeArchived=true');

      await pause();
      const request = await page.answer(customers([hotel]));

      expect(router.url).toBe('/customers?search=hot&includeArchived=true');
      expect(request.request.params.get('search')).toBe('hot');
      expect(page.rows()).toHaveLength(1);
    });
  });

  describe('Show archived', () => {
    it('is off for a plain address and on when the address says so', async () => {
      page = await CustomersPage.show();
      expect(page.archived.checked).toBe(false);

      await page.harness.navigateByUrl('/customers?includeArchived=true');
      await page.answer();
      expect(page.archived.checked).toBe(true);
    });

    it('writes the choice to the address and starts at the first page', async () => {
      page = await CustomersPage.show(customers(), '/customers?search=a&page=2');

      await page.press(page.archived);
      const request = await page.answer(customers([bakery, mill]));

      expect(router.url).toBe('/customers?search=a&includeArchived=true');
      expect(request.request.params.get('includeArchived')).toBe('true');
    });
  });

  describe('paging', () => {
    it('shows where the page is in the whole list', async () => {
      page = await CustomersPage.show(
        customers([bakery], { page: 2, pageSize: 10, total: 11 }),
        '/customers?page=2&pageSize=10',
      );

      const paginator = await page.loader.getHarness(MatPaginatorHarness);

      expect(await paginator.getRangeLabel()).toBe('11 – 11 of 11');
    });

    it('writes the next page to the address', async () => {
      page = await CustomersPage.show(customers([bakery], { total: 60 }));
      const paginator = await page.loader.getHarness(MatPaginatorHarness);

      const turned = paginator.goToNextPage();
      (await nextRequestTo(CUSTOMERS_URL)).flush(customers([hotel], { page: 2, total: 60 }));
      await turned;

      expect(router.url).toBe('/customers?page=2');
    });
  });

  describe('Archive', () => {
    beforeEach(async () => {
      page = await CustomersPage.show();
      // A click of a user puts the focus on the button. A click from code does not.
      page.actions('Bakery Sommer')['Archive'].focus();
      page.actions('Bakery Sommer')['Archive'].click();
      await page.rest();
    });

    it('asks first and says what it means', () => {
      expect(page.dialog.text).toContain('Archive Bakery Sommer?');
      expect(page.dialog.text).toContain(
        "An archived customer can't get new orders. Its orders stay. This can't be undone.",
      );
    });

    it('sends nothing when the question is left with Back', async () => {
      await page.dialog.click('Back');

      expect(page.dialog.isOpen).toBe(false);
    });

    it('moves the focus to the heading after archiving, because the button is gone', async () => {
      await page.press(page.dialog.button('Archive'));
      (await nextRequestTo(ARCHIVE_URL)).flush({ ...bakery, isArchived: true });
      await settle();
      await page.answer(customers([hotel]));

      expect(document.activeElement).toBe(page.root.querySelector('h1'));
    });

    it('leaves the focus on the button when the question is left with Back', async () => {
      await page.dialog.click('Back');
      await page.rest();

      expect(document.activeElement).toBe(page.actions('Bakery Sommer')['Archive']);
    });

    it('archives the customer, closes the question and loads the list again', async () => {
      await page.press(page.dialog.button('Archive'));
      const request = await nextRequestTo(ARCHIVE_URL);
      request.flush({ ...bakery, isArchived: true });
      await settle();
      await page.answer(customers([hotel]));

      expect(request.request.method).toBe('POST');
      expect(page.dialog.isOpen).toBe(false);
      expect(page.rows()).toHaveLength(1);
    });

    it('sends one request for a double click', async () => {
      page.dialog.button('Archive').click();
      page.dialog.button('Archive').click();
      await settle();

      http.expectOne(ARCHIVE_URL).flush({ ...bakery, isArchived: true });
      await settle();
      await page.answer(customers([hotel]));
    });

    for (const [name, status, text] of [
      ['no answer', null, 'No answer from the server. Try again.'],
      ['a server error', 500, 'The server reported an error. Try again.'],
    ] as const) {
      it(`keeps the question open after ${name}`, async () => {
        await page.press(page.dialog.button('Archive'));
        const request = await nextRequestTo(ARCHIVE_URL);
        if (status) {
          fail(request, status);
        } else {
          request.error(new ProgressEvent('error'));
        }
        await page.rest();

        expect(page.dialog.alerts()).toEqual([text]);
        expect(page.dialog.button('Archive').disabled).toBe(false);
      });
    }

    it('closes the question and loads the list again when the customer is gone', async () => {
      await page.press(page.dialog.button('Archive'));
      fail(await nextRequestTo(ARCHIVE_URL), 404);
      await settle();
      await page.answer(customers([hotel]));

      expect(page.dialog.isOpen).toBe(false);
      expect(page.rows()).toHaveLength(1);
    });

    it('closes the question when the page goes away', async () => {
      await page.harness.navigateByUrl('/work-orders');
      await page.rest();

      expect(page.dialog.isOpen).toBe(false);
    });
  });
});
