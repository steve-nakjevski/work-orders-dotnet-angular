import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatAutocompleteHarness } from '@angular/material/autocomplete/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatSelectHarness } from '@angular/material/select/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { Customer } from '../customers/customer.model';
import {
  BlankPage,
  CUSTOMERS_URL,
  fail,
  nextRequestTo,
  ORDERS_URL,
  settle,
  startLoggedIn,
} from '../testing/http';
import { Page } from '../testing/page';
import { allowed, detail, ORDER_ID, ORDER_URL, STALE } from '../testing/work-order-detail';
import { bakery, BAKERY } from '../testing/work-order-list';
import { ListAddress } from '../core/list-address';
import { WorkOrder } from './work-order.model';
import { WorkOrderForm } from './work-order-form';

const HOTEL = '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d';
const NEW_ID = '1f2e3d4c-5b6a-4978-8a9b-0c1d2e3f4a5b';
const hotel: Customer = { ...bakery, id: HOTEL, name: 'Hotel Sommer' };

/** A little longer than the pause the customer field waits for. */
const pause = () => new Promise<void>((resolve) => setTimeout(resolve, 350));

/** The form in a test. */
class FormPage extends Page {
  readonly loader: HarnessLoader;

  private constructor(readonly harness: RouterTestingHarness) {
    super(harness.fixture);
    this.loader = TestbedHarnessEnvironment.documentRootLoader(harness.fixture);
  }

  /** Opens the page for a new order. The step before runs when the user is logged in. */
  static async create(before: () => void = () => undefined): Promise<FormPage> {
    await startLoggedIn();
    before();
    const page = new FormPage(await RouterTestingHarness.create('/work-orders/new'));
    await page.rest();
    return page;
  }

  /** Opens the edit page with this order in the form. */
  static async edit(order: WorkOrder): Promise<FormPage> {
    const page = await FormPage.open();
    (await nextRequestTo(ORDER_URL)).flush(order);
    await page.rest();
    return page;
  }

  /** Opens the edit page and leaves its request for the order open. */
  static async open(): Promise<FormPage> {
    await startLoggedIn();
    return new FormPage(await RouterTestingHarness.create(`/work-orders/${ORDER_ID}/edit`));
  }

  async rest(): Promise<void> {
    await settle();
    await this.harness.fixture.whenStable();
  }

  /** Types a part of a name, answers the search and picks the customer. */
  async pick(customer: Customer): Promise<void> {
    const field = await this.loader.getHarness(MatAutocompleteHarness);
    await field.enterText(customer.name.slice(0, 3));
    await pause();
    (await nextRequestTo(CUSTOMERS_URL)).flush({
      items: [customer],
      page: 1,
      pageSize: 10,
      total: 1,
    });
    await this.rest();
    await this.rest();
    await field.selectOption({ text: customer.name });
  }

  /** A click that starts a request. The page is not at rest until the answer is there. */
  async press(name: string): Promise<void> {
    this.button(name).click();
    await settle();
  }

  async fill(): Promise<void> {
    await this.pick(bakery);
    await this.type('Title', 'Oven does not heat');
    await this.type('Appliance', 'Oven BO 300');
  }

  errors(): string[] {
    return Array.from(this.root.querySelectorAll('mat-error')).map(
      (item) => item.textContent?.trim() ?? '',
    );
  }

  status(): string | undefined {
    return this.root.querySelector('[role="status"]')?.textContent?.trim();
  }
}

describe('WorkOrderForm', () => {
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
          { path: 'work-orders', component: BlankPage },
          { path: 'work-orders/new', component: WorkOrderForm },
          { path: 'work-orders/:id/edit', component: WorkOrderForm },
          { path: 'work-orders/:id', component: BlankPage },
        ]),
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  describe('for a new order', () => {
    it('starts empty with the focus in the customer field', async () => {
      page = await FormPage.create();

      expect(page.root.querySelector('h1')?.textContent).toBe('New work order');
      expect(document.activeElement).toBe(page.input('Customer'));
      expect(page.input('Title').value).toBe('');
      expect(await (await page.loader.getHarness(MatSelectHarness)).getValueText()).toBe('Normal');
    });

    it('marks the customer, the title and the appliance as needed', async () => {
      page = await FormPage.create();

      const marked = Array.from(page.root.querySelectorAll('label'))
        .filter((label) => label.querySelector('.mat-mdc-form-field-required-marker'))
        .map((label) => label.textContent?.trim());

      expect(marked).toEqual(['Customer', 'Title', 'Appliance']);
    });

    it('offers the customers that match the text, without archived ones', async () => {
      page = await FormPage.create();
      const field = await page.loader.getHarness(MatAutocompleteHarness);

      await field.enterText('som');
      await pause();
      const request = await nextRequestTo(CUSTOMERS_URL);
      request.flush({ items: [bakery, hotel], page: 1, pageSize: 10, total: 2 });
      await page.rest();
      await page.rest();

      expect(request.request.params.get('search')).toBe('som');
      expect(request.request.params.get('includeArchived')).toBe('false');
      expect(request.request.params.get('pageSize')).toBe('10');
      const names = await Promise.all((await field.getOptions()).map((option) => option.getText()));
      expect(names).toEqual(['Bakery Sommer', 'Hotel Sommer']);
    });

    it('sends what was typed and opens the new order', async () => {
      page = await FormPage.create();
      await page.fill();
      await page.type('Description', ' Stays cold. ');
      await page.type('Due date', '2026-04-02');
      await (await page.loader.getHarness(MatSelectHarness)).clickOptions({ text: 'Urgent' });

      await page.press('Save');
      const request = await nextRequestTo(ORDERS_URL);
      request.flush(detail({ id: NEW_ID }), { status: 201, statusText: 'Created' });
      await page.rest();

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({
        customerId: BAKERY,
        title: 'Oven does not heat',
        description: 'Stays cold.',
        appliance: 'Oven BO 300',
        priority: 'urgent',
        dueDate: '2026-04-02',
      });
      expect(router.url).toBe(`/work-orders/${NEW_ID}`);
    });

    it('sends nothing for a description and a due date that are left empty', async () => {
      page = await FormPage.create();
      await page.fill();

      await page.press('Save');
      const request = await nextRequestTo(ORDERS_URL);
      request.flush(detail({ id: NEW_ID }));
      await page.rest();

      expect(request.request.body.description).toBeNull();
      expect(request.request.body.dueDate).toBeNull();
      expect(request.request.body.priority).toBe('normal');
    });

    it('does not send half a date as no date, and says what is missing', async () => {
      page = await FormPage.create();
      await page.fill();
      page.typeHalfDate('Due date');

      page.button('Save').click();
      await page.rest();

      expect(page.errors()).toEqual(['Enter a full date.']);

      page.typeDate('Due date', '2026-04-02');
      await page.press('Save');
      const request = await nextRequestTo(ORDERS_URL);
      request.flush(detail({ id: NEW_ID }));
      await page.rest();

      expect(request.request.body.dueDate).toBe('2026-04-02');
    });

    it('sends one request for a double click', async () => {
      page = await FormPage.create();
      await page.fill();

      page.button('Save').click();
      page.button('Save').click();
      await settle();

      expect(page.button('Save').disabled).toBe(true);
      http.expectOne(ORDERS_URL).flush(detail({ id: NEW_ID }));
      await page.rest();
    });

    it('saves when the form is sent, as Enter in a field does', async () => {
      page = await FormPage.create();
      await page.fill();

      expect(page.button('Save').type).toBe('submit');
      page.root.querySelector('form')?.requestSubmit();
      page.root.querySelector('form')?.requestSubmit();
      await settle();

      http.expectOne(ORDERS_URL).flush(detail({ id: NEW_ID }));
      await page.rest();
      expect(router.url).toBe(`/work-orders/${NEW_ID}`);
    });

    it('asks for the fields that are needed and sends nothing', async () => {
      page = await FormPage.create();

      await page.click('Save');

      expect(page.errors()).toEqual([
        'Choose a customer from the list.',
        'Enter a title.',
        'Enter an appliance.',
      ]);
    });

    it('does not take a name that was typed and not picked', async () => {
      page = await FormPage.create();
      await page.fill();

      page.enter('Customer', 'Bakery');
      await pause();
      (await nextRequestTo(CUSTOMERS_URL)).flush({ items: [], page: 1, pageSize: 10, total: 0 });
      await page.rest();
      await page.click('Save');

      expect(page.errors()).toEqual(['Choose a customer from the list.']);
    });

    it('shows the errors of the server next to their fields', async () => {
      page = await FormPage.create();
      await page.fill();

      await page.press('Save');
      fail(await nextRequestTo(ORDERS_URL), 400, {
        code: 'request.invalid',
        errors: {
          customerId: ['This customer does not exist.'],
          title: ['The title must have 3 to 120 characters.'],
        },
      });
      await page.rest();

      expect(page.errors()).toEqual([
        'This customer does not exist.',
        'The title must have 3 to 120 characters.',
      ]);
      expect(page.alerts()).toEqual([]);
      expect(page.button('Save').disabled).toBe(false);
    });

    it('shows a refusal of the server above the buttons', async () => {
      page = await FormPage.create();
      await page.fill();

      await page.press('Save');
      fail(await nextRequestTo(ORDERS_URL), 409, {
        code: 'work_order.customer_archived',
        detail: "An archived customer can't get new orders.",
      });
      await page.rest();

      expect(page.alerts()).toEqual(["An archived customer can't get new orders."]);
    });

    for (const [name, answer, text] of [
      ['no answer', null, 'No answer from the server.'],
      ['a server error', 500, 'The server reported an error.'],
    ] as const) {
      it(`says after ${name} that the order may be saved, and keeps the text`, async () => {
        page = await FormPage.create();
        await page.fill();

        await page.press('Save');
        const request = await nextRequestTo(ORDERS_URL);
        if (answer) {
          fail(request, answer);
        } else {
          request.error(new ProgressEvent('error'));
        }
        await page.rest();

        expect(page.alerts()).toEqual([
          `${text} It may have been saved. Check the list before you save again, or it could be created twice.`,
        ]);
        const link = page.link('Open the work orders in a new tab');
        expect(link.getAttribute('href')).toBe('/work-orders');
        expect(link.target).toBe('_blank');
        expect(page.input('Title').value).toBe('Oven does not heat');
        expect(page.input('Customer').value).toBe('Bakery Sommer');
        expect(router.url).toBe('/work-orders/new');
      });
    }

    it('goes back to the list as the user left it with Cancel', async () => {
      page = await FormPage.create(() =>
        TestBed.inject(ListAddress).remember('workOrders', { status: 'new' }),
      );

      expect(page.link('Cancel').getAttribute('href')).toBe('/work-orders?status=new');
    });
  });

  describe('for an edit', () => {
    const editable = (changes: Partial<WorkOrder> = {}) =>
      detail({ status: 'new', allowedActions: allowed('edit', 'changeCustomer'), ...changes });

    it('shows the order in the form', async () => {
      page = await FormPage.edit(editable());

      expect(page.root.querySelector('h1')?.textContent).toBe('Edit work order WO-000123');
      expect(document.activeElement).toBe(page.input('Customer'));
      expect(page.input('Customer').value).toBe('Bakery Sommer');
      expect(page.input('Title').value).toBe('Washing machine does not drain');
      expect(page.input('Appliance').value).toBe('Washing machine WM 500');
      expect(page.input('Description').value).toBe('Water stays in the drum after the programme.');
      expect(page.input('Due date').value).toBe('2026-03-29');
      expect(await (await page.loader.getHarness(MatSelectHarness)).getValueText()).toBe('High');
    });

    it('sends the version the form was loaded with and goes back to the order', async () => {
      page = await FormPage.edit(editable());
      await page.pick(hotel);
      await page.type('Title', 'Washing machine leaks');

      await page.press('Save');
      const request = await nextRequestTo(ORDER_URL);
      request.flush(editable({ version: 8 }));
      await page.rest();

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({
        customerId: HOTEL,
        title: 'Washing machine leaks',
        description: 'Water stays in the drum after the programme.',
        appliance: 'Washing machine WM 500',
        priority: 'high',
        dueDate: '2026-03-29',
        version: 7,
      });
      expect(router.url).toBe(`/work-orders/${ORDER_ID}`);
    });

    it('sends one request for a double click', async () => {
      page = await FormPage.edit(editable());

      page.button('Save').click();
      page.button('Save').click();
      await settle();

      http.expectOne(ORDER_URL).flush(editable({ version: 8 }));
      await page.rest();
    });

    it('shows the customer as text when it can not be changed, and sends it again', async () => {
      page = await FormPage.edit(detail({ allowedActions: allowed('edit') }));

      expect(page.root.querySelector('label[for]')?.textContent?.trim()).toBe('Title');
      expect(page.root.querySelector('.customer')?.textContent).toContain('Bakery Sommer');
      expect(document.activeElement).toBe(page.input('Title'));

      await page.press('Save');
      const request = await nextRequestTo(ORDER_URL);
      request.flush(detail());
      await page.rest();

      expect(request.request.body.customerId).toBe(BAKERY);
    });

    it('can save an order whose own customer is archived', async () => {
      const order = editable();
      order.customer.isArchived = true;
      page = await FormPage.edit(order);

      expect(page.text).toContain('This customer is archived. The order can keep it.');
      await page.type('Title', 'Washing machine leaks');
      await page.press('Save');
      const request = await nextRequestTo(ORDER_URL);
      request.flush(order);
      await page.rest();

      expect(request.request.body.customerId).toBe(BAKERY);
      expect(router.url).toBe(`/work-orders/${ORDER_ID}`);
    });

    it('says that an order can not be edited and shows no form', async () => {
      page = await FormPage.edit(detail({ status: 'closed', allowedActions: [] }));

      expect(page.text).toContain("This work order can't be edited.");
      expect(page.root.querySelector('form')).toBeNull();
      expect(page.link('Back to the work order').getAttribute('href')).toBe(
        `/work-orders/${ORDER_ID}`,
      );
    });

    it('says that an order does not exist', async () => {
      page = await FormPage.open();
      fail(await nextRequestTo(ORDER_URL), 404);
      await page.rest();

      expect(page.root.querySelector('h1')?.textContent).toBe('Work order not found');
      expect(page.root.querySelector('form')).toBeNull();
      expect(page.link('Go to the work orders').getAttribute('href')).toBe('/work-orders');
    });

    it('says that the order could not be loaded and can try again', async () => {
      page = await FormPage.open();
      expect(page.status()).toBe('Loading...');
      expect(page.root.querySelector('app-loading .form')).not.toBeNull();
      fail(await nextRequestTo(ORDER_URL), 500);
      await page.rest();

      expect(page.alerts()).toEqual(['The work order could not be loaded.']);
      await page.press('Retry');
      (await nextRequestTo(ORDER_URL)).flush(editable());
      await page.rest();

      expect(page.input('Title').value).toBe('Washing machine does not drain');
    });

    it('shows the errors of the server next to their fields', async () => {
      page = await FormPage.edit(editable());

      await page.press('Save');
      fail(await nextRequestTo(ORDER_URL), 400, {
        code: 'request.invalid',
        errors: { appliance: ['The appliance must have 2 to 120 characters.'] },
      });
      await page.rest();

      expect(page.errors()).toEqual(['The appliance must have 2 to 120 characters.']);
    });

    describe('with a version that is stale', () => {
      beforeEach(async () => {
        page = await FormPage.edit(editable());
        await page.type('Title', 'Washing machine leaks');
        await page.press('Save');
        fail(await nextRequestTo(ORDER_URL), 409, STALE);
        await page.rest();
      });

      it('keeps the typed text and offers Reload', () => {
        expect(page.alerts()).toEqual(['Someone else changed this order.']);
        expect(page.button('Reload')).toBeTruthy();
        expect(page.input('Title').value).toBe('Washing machine leaks');
        expect(router.url).toBe(`/work-orders/${ORDER_ID}/edit`);
      });

      it('takes the new order after Reload, keeps the typed text and sends the new version', async () => {
        await page.press('Reload');
        (await nextRequestTo(ORDER_URL)).flush(
          editable({ version: 9, appliance: 'Washing machine WM 700', title: 'Other title' }),
        );
        await page.rest();

        expect(page.alerts()).toEqual([]);
        expect(page.status()).toBe(
          'The order was loaded again. Your changes are still in the form. Check them and save.',
        );
        expect(page.input('Title').value).toBe('Washing machine leaks');
        expect(page.input('Appliance').value).toBe('Washing machine WM 700');

        await page.press('Save');
        const request = await nextRequestTo(ORDER_URL);
        request.flush(editable({ version: 10 }));
        await page.rest();

        expect(request.request.body.version).toBe(9);
        expect(request.request.body.title).toBe('Washing machine leaks');
        expect(request.request.body.appliance).toBe('Washing machine WM 700');
      });

      it('says that the order can not be edited when the Reload shows that', async () => {
        await page.press('Reload');
        (await nextRequestTo(ORDER_URL)).flush(detail({ status: 'closed', allowedActions: [] }));
        await page.rest();

        expect(page.text).toContain("This work order can't be edited.");
        expect(page.root.querySelector('form')).toBeNull();
      });
    });

    describe('when a Reload shows that the customer can no longer be changed', () => {
      const started = () => detail({ version: 9, allowedActions: allowed('edit') });

      async function staleThenReload(): Promise<void> {
        await page.press('Save');
        fail(await nextRequestTo(ORDER_URL), 409, STALE);
        await page.rest();
        await page.press('Reload');
        (await nextRequestTo(ORDER_URL)).flush(started());
        await page.rest();
      }

      async function savedCustomer(): Promise<string> {
        await page.press('Save');
        const request = await nextRequestTo(ORDER_URL);
        request.flush(started());
        await page.rest();
        return request.request.body.customerId;
      }

      it('sends the customer of the order, not the one that was picked before', async () => {
        page = await FormPage.edit(editable());
        await page.pick(hotel);
        await staleThenReload();

        expect(page.root.querySelector('.customer')?.textContent).toContain('Bakery Sommer');
        expect(await savedCustomer()).toBe(BAKERY);
      });

      it('sends the customer of the order when only a part of a name was typed', async () => {
        page = await FormPage.edit(editable());
        await page.press('Save');
        fail(await nextRequestTo(ORDER_URL), 409, STALE);
        await page.rest();
        await page.type('Customer', 'Hot');
        await pause();
        (await nextRequestTo(CUSTOMERS_URL)).flush({ items: [], page: 1, pageSize: 10, total: 0 });
        await page.rest();
        await page.press('Reload');
        (await nextRequestTo(ORDER_URL)).flush(started());
        await page.rest();

        expect(await savedCustomer()).toBe(BAKERY);
      });
    });

    it('offers Reload after no answer, because the edit may be saved', async () => {
      page = await FormPage.edit(editable());

      await page.press('Save');
      (await nextRequestTo(ORDER_URL)).error(new ProgressEvent('error'));
      await page.rest();

      expect(page.alerts()).toEqual(['No answer from the server. Reload to see if it was saved.']);
      expect(page.button('Reload')).toBeTruthy();
    });

    it('says that the order is gone when the save finds none', async () => {
      page = await FormPage.edit(editable());

      await page.press('Save');
      fail(await nextRequestTo(ORDER_URL), 404);
      await page.rest();

      expect(page.root.querySelector('h1')?.textContent).toBe('Work order not found');
    });

    it('goes back to the order with Cancel', async () => {
      page = await FormPage.edit(editable());

      expect(page.link('Cancel').getAttribute('href')).toBe(`/work-orders/${ORDER_ID}`);
    });
  });
});
