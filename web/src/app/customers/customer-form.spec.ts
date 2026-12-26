import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { ListAddress } from '../core/list-address';
import { hotel, HOTEL } from '../testing/customers';
import {
  BlankPage,
  CUSTOMERS_URL,
  fail,
  nextRequestTo,
  settle,
  startLoggedIn,
} from '../testing/http';
import { Page } from '../testing/page';
import { Customer } from './customer.model';
import { CustomerForm } from './customer-form';

const HOTEL_URL = `${CUSTOMERS_URL}/${HOTEL}`;

/** The user comes from the second page of a search in the customers list. */
const leaveList = () =>
  TestBed.inject(ListAddress).remember('customers', { search: 'hotel', page: '2' });
const LIST_AS_LEFT = '/customers?search=hotel&page=2';

/** The form in a test. */
class FormPage extends Page {
  private constructor(readonly harness: RouterTestingHarness) {
    super(harness.fixture);
  }

  static async create(): Promise<FormPage> {
    await startLoggedIn();
    leaveList();
    const page = new FormPage(await RouterTestingHarness.create('/customers/new'));
    await page.rest();
    return page;
  }

  /** Opens the edit page with this customer in the form. */
  static async edit(customer: Customer = hotel): Promise<FormPage> {
    const page = await FormPage.open();
    (await nextRequestTo(HOTEL_URL)).flush(customer);
    await page.rest();
    return page;
  }

  /** Opens the edit page and leaves its request for the customer open. */
  static async open(): Promise<FormPage> {
    await startLoggedIn();
    leaveList();
    return new FormPage(await RouterTestingHarness.create(`/customers/${HOTEL}/edit`));
  }

  async rest(): Promise<void> {
    await settle();
    await this.harness.fixture.whenStable();
  }

  /** A click that starts a request. The page is not at rest until the answer is there. */
  async press(name: string): Promise<void> {
    this.button(name).click();
    await settle();
  }

  async fill(): Promise<void> {
    await this.type('Name', ' Cafe Morgenrot ');
    await this.type('Phone', '030 555 03 03');
  }

  errors(): string[] {
    return Array.from(this.root.querySelectorAll('mat-error')).map(
      (item) => item.textContent?.trim() ?? '',
    );
  }

  get heading(): string | null | undefined {
    return this.root.querySelector('h1')?.textContent;
  }
}

describe('CustomerForm', () => {
  let http: HttpTestingController;
  let router: Router;
  let page: FormPage;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'customers', component: BlankPage },
          { path: 'customers/new', component: CustomerForm },
          { path: 'customers/:id/edit', component: CustomerForm },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  describe('for a new customer', () => {
    it('starts empty with the focus in the name', async () => {
      page = await FormPage.create();

      expect(page.heading).toBe('New customer');
      expect(page.input('Name').value).toBe('');
      expect(document.activeElement).toBe(page.input('Name'));
    });

    it('sends what was typed and goes back to the customers as the user left them', async () => {
      page = await FormPage.create();
      await page.fill();
      await page.type('Email', 'hello@cafe-morgenrot.example.com');
      await page.type('Address', 'Marktplatz 2, Berlin');

      await page.press('Save');
      const request = await nextRequestTo(CUSTOMERS_URL);

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({
        name: 'Cafe Morgenrot',
        phone: '030 555 03 03',
        email: 'hello@cafe-morgenrot.example.com',
        address: 'Marktplatz 2, Berlin',
      });

      request.flush({ ...hotel, name: 'Cafe Morgenrot' });
      await page.rest();
      expect(router.url).toBe(LIST_AS_LEFT);
    });

    it('sends nothing for an email and an address that are left empty', async () => {
      page = await FormPage.create();
      await page.fill();
      await page.type('Email', '  ');

      await page.press('Save');
      const request = await nextRequestTo(CUSTOMERS_URL);

      expect(request.request.body.email).toBeNull();
      expect(request.request.body.address).toBeNull();
      request.flush(hotel);
      await page.rest();
    });

    it('sends one request for a double click', async () => {
      page = await FormPage.create();
      await page.fill();

      page.button('Save').click();
      page.button('Save').click();
      await settle();

      http.expectOne(CUSTOMERS_URL).flush(hotel);
      await page.rest();
    });

    it('saves when the form is sent, as Enter in a field does', async () => {
      page = await FormPage.create();
      await page.fill();

      expect(page.button('Save').type).toBe('submit');
      page.root.querySelector('form')?.requestSubmit();
      page.root.querySelector('form')?.requestSubmit();
      await settle();

      http.expectOne(CUSTOMERS_URL).flush(hotel);
      await page.rest();
      expect(router.url).toBe(LIST_AS_LEFT);
    });

    it('asks for the fields that are needed and sends nothing', async () => {
      page = await FormPage.create();

      await page.click('Save');

      expect(page.errors()).toEqual(['Enter a name.', 'Enter a phone number.']);
    });

    it('shows the errors of the server next to their fields', async () => {
      page = await FormPage.create();
      await page.fill();
      await page.type('Email', 'hello');

      await page.press('Save');
      fail(await nextRequestTo(CUSTOMERS_URL), 400, {
        errors: {
          phone: ['Phone must be between 5 and 30 characters.'],
          email: ['Email is not a valid address.'],
        },
      });
      await page.rest();

      expect(page.errors()).toEqual([
        'Phone must be between 5 and 30 characters.',
        'Email is not a valid address.',
      ]);
      expect(page.alerts()).toEqual([]);
      expect(page.button('Save').disabled).toBe(false);
    });

    for (const [name, status, text] of [
      ['no answer', null, 'No answer from the server.'],
      ['a server error', 500, 'The server reported an error.'],
    ] as const) {
      it(`says after ${name} that the customer may be saved, and keeps the text`, async () => {
        page = await FormPage.create();
        await page.fill();

        await page.press('Save');
        const request = await nextRequestTo(CUSTOMERS_URL);
        if (status) {
          fail(request, status);
        } else {
          request.error(new ProgressEvent('error'));
        }
        await page.rest();

        expect(page.alerts()).toEqual([
          `${text} It may have been saved. Check the list before you save again, or it could be created twice.`,
        ]);
        const link = page.link('Open the customers in a new tab');
        expect(link.getAttribute('href')).toBe('/customers');
        expect(link.target).toBe('_blank');
        expect(page.input('Name').value).toBe(' Cafe Morgenrot ');
        expect(router.url).toBe('/customers/new');
      });
    }

    it('goes back to the customers as the user left them with Cancel', async () => {
      page = await FormPage.create();

      expect(page.link('Cancel').getAttribute('href')).toBe(LIST_AS_LEFT);
    });
  });

  describe('for an edit', () => {
    it('says that it loads, then shows the customer with the focus in the name', async () => {
      page = await FormPage.open();
      await page.rest();
      expect(page.root.querySelector('[role="status"]')?.textContent).toBe('Loading...');
      expect(page.root.querySelector('app-loading .form')).not.toBeNull();

      (await nextRequestTo(HOTEL_URL)).flush(hotel);
      await page.rest();

      expect(page.heading).toBe('Edit customer');
      expect(page.input('Name').value).toBe('Hotel Lindenhof');
      expect(page.input('Phone').value).toBe('030 555 02 02');
      expect(page.input('Email').value).toBe('service@hotel-lindenhof.example.com');
      expect(page.input('Address').value).toBe('Lindenweg 4, Berlin');
      expect(document.activeElement).toBe(page.input('Name'));
    });

    it('sends all four fields again and goes back to the customers as the user left them', async () => {
      page = await FormPage.edit();
      await page.type('Phone', '030 555 09 09');
      await page.type('Address', '');

      await page.press('Save');
      const request = await nextRequestTo(HOTEL_URL);

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({
        name: 'Hotel Lindenhof',
        phone: '030 555 09 09',
        email: 'service@hotel-lindenhof.example.com',
        address: null,
      });

      request.flush(hotel);
      await page.rest();
      expect(router.url).toBe(LIST_AS_LEFT);
    });

    it('says that the customer is archived', async () => {
      page = await FormPage.edit({ ...hotel, isArchived: true });

      expect(page.text).toContain('This customer is archived.');
    });

    it('shows the errors of the server next to their fields', async () => {
      page = await FormPage.edit();

      await page.press('Save');
      fail(await nextRequestTo(HOTEL_URL), 400, {
        errors: { name: ['Name must be between 2 and 120 characters.'] },
      });
      await page.rest();

      expect(page.errors()).toEqual(['Name must be between 2 and 120 characters.']);
    });

    it('says after no answer to try again, because a second save changes nothing more', async () => {
      page = await FormPage.edit();

      await page.press('Save');
      (await nextRequestTo(HOTEL_URL)).error(new ProgressEvent('error'));
      await page.rest();

      expect(page.alerts()).toEqual(['No answer from the server. Try again.']);
      expect(page.root.querySelector('a[target="_blank"]')).toBeNull();
    });

    it('says that a customer does not exist', async () => {
      page = await FormPage.open();
      fail(await nextRequestTo(HOTEL_URL), 404);
      await page.rest();

      expect(page.heading).toBe('Customer not found');
      expect(page.link('Go to the customers').getAttribute('href')).toBe(LIST_AS_LEFT);
      expect(page.root.querySelector('form')).toBeNull();
    });

    it('says that the customer is gone when the save finds none', async () => {
      page = await FormPage.edit();

      await page.press('Save');
      fail(await nextRequestTo(HOTEL_URL), 404);
      await page.rest();

      expect(page.heading).toBe('Customer not found');
    });

    it('says that the customer could not be loaded and can try again', async () => {
      page = await FormPage.open();
      fail(await nextRequestTo(HOTEL_URL), 500);
      await page.rest();

      expect(page.alerts()).toEqual(['The customer could not be loaded.']);

      await page.press('Retry');
      (await nextRequestTo(HOTEL_URL)).flush(hotel);
      await page.rest();

      expect(page.input('Name').value).toBe('Hotel Lindenhof');
    });
  });
});
