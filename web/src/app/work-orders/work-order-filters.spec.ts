import { Location } from '@angular/common';
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatAutocompleteHarness } from '@angular/material/autocomplete/testing';
import { MatCheckboxHarness } from '@angular/material/checkbox/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { Router } from '@angular/router';
import { Customer } from '../customers/customer.model';
import {
  CUSTOMERS_URL,
  fail,
  manager,
  nextRequestTo,
  ORDERS_URL,
  settle,
  technician,
  TECHNICIANS_URL,
} from '../testing/http';
import {
  BAKERY,
  ListPage,
  NORA,
  order,
  paged,
  provideListPage,
  staff,
  TIMO,
} from '../testing/work-order-list';

const HOTEL = '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d';
const SOMEONE = '4e3d2c1b-0a9f-4e8d-9c7b-6a5f4e3d2c1b';

const customer = (changes: Partial<Customer>): Customer => ({
  id: BAKERY,
  name: 'Bakery Sommer',
  phone: '030 555 01 01',
  email: null,
  address: null,
  isArchived: false,
  ...changes,
});

/** A little longer than the pause the search fields wait for. */
const pause = () => new Promise<void>((resolve) => setTimeout(resolve, 350));

describe('WorkOrderFilters', () => {
  let http: HttpTestingController;
  let router: Router;
  let list: ListPage;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideListPage() });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  async function select(label: string): Promise<MatSelectHarness> {
    const field = await list.loader.getHarness(
      MatFormFieldHarness.with({ floatingLabelText: label }),
    );
    const control = await field.getControl(MatSelectHarness);
    if (!control) {
      throw new Error(`No select with the label "${label}"`);
    }
    return control;
  }

  const valueOf = async (label: string) => (await select(label)).getValueText();
  const overdue = () => list.loader.getHarness(MatCheckboxHarness.with({ label: 'Overdue only' }));
  const summary = () =>
    list.root.querySelector('summary')?.textContent?.replace(/\s+/g, ' ').trim();
  const hasField = (label: string) =>
    Array.from(list.root.querySelectorAll('label')).some(
      (item) => item.textContent?.trim() === label,
    );

  describe('the controls', () => {
    it('show the filters of the address', async () => {
      list = await ListPage.show(
        paged([order()]),
        `/work-orders?status=new&status=assigned&priority=urgent&technicianId=${TIMO}` +
          '&overdue=true&createdFrom=2026-03-01&createdTo=2026-03-31' +
          '&completedFrom=2026-04-01&completedTo=2026-04-30' +
          '&dueFrom=2026-05-04&dueTo=2026-05-10&search=pump',
      );

      expect(await valueOf('Status')).toBe('New, Assigned');
      expect(await valueOf('Priority')).toBe('Urgent');
      expect(await valueOf('Technician')).toBe('Timo Berg');
      expect(await (await overdue()).isChecked()).toBe(true);
      expect(list.input('Created from').value).toBe('2026-03-01');
      expect(list.input('Created to').value).toBe('2026-03-31');
      expect(list.input('Completed from').value).toBe('2026-04-01');
      expect(list.input('Completed to').value).toBe('2026-04-30');
      expect(list.input('Due from').value).toBe('2026-05-04');
      expect(list.input('Due to').value).toBe('2026-05-10');
      expect(list.input('Search').value).toBe('pump');
    });

    it('are empty for a plain address', async () => {
      list = await ListPage.show();

      expect(await valueOf('Status')).toBe('');
      expect(await valueOf('Priority')).toBe('');
      expect(await (await overdue()).isChecked()).toBe(false);
      expect(list.input('Created from').value).toBe('');
      expect(list.input('Search').value).toBe('');
    });

    it('follow the Back button', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');
      await list.goTo('/work-orders?priority=high&search=pump&overdue=true');

      TestBed.inject(Location).back();
      await list.answer();

      expect(router.url).toBe('/work-orders?status=new');
      expect(await valueOf('Status')).toBe('New');
      expect(await valueOf('Priority')).toBe('');
      expect(await (await overdue()).isChecked()).toBe(false);
      expect(list.input('Search').value).toBe('');
    });
  });

  describe('a change', () => {
    it('writes the statuses to the address and starts at the first page', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?sort=dueDate&page=3');
      const status = await select('Status');

      const request = await list.reloadAfter(status.clickOptions({ text: 'New' }));
      expect(router.url).toBe('/work-orders?status=new&sort=dueDate');
      expect(request.request.params.getAll('status')).toEqual(['new']);
      expect(request.request.params.get('page')).toBeNull();

      await list.reloadAfter(status.clickOptions({ text: 'Waiting for parts' }));
      expect(router.url).toBe('/work-orders?status=new&status=waitingForParts&sort=dueDate');
    });

    it('writes the priority to the address, and Any takes it away', async () => {
      list = await ListPage.show();
      const priority = await select('Priority');

      await list.reloadAfter(priority.clickOptions({ text: 'High' }));
      expect(router.url).toBe('/work-orders?priority=high');

      await list.reloadAfter(priority.clickOptions({ text: 'Any' }));
      expect(router.url).toBe('/work-orders');
    });

    it('writes the technician to the address', async () => {
      list = await ListPage.show();

      await list.reloadAfter((await select('Technician')).clickOptions({ text: 'Nora Falk' }));

      expect(router.url).toBe(`/work-orders?technicianId=${NORA}`);
    });

    it('writes "overdue only" to the address', async () => {
      list = await ListPage.show();

      await list.reloadAfter((await overdue()).check());

      expect(router.url).toBe('/work-orders?overdue=true');
    });

    it.each([
      ['Created from', 'createdFrom'],
      ['Created to', 'createdTo'],
      ['Completed from', 'completedFrom'],
      ['Completed to', 'completedTo'],
      ['Due from', 'dueFrom'],
      ['Due to', 'dueTo'],
    ])('writes the date "%s" to the address', async (label, name) => {
      list = await ListPage.show(paged([order()]), '/work-orders?page=2');

      list.enter(label, '2026-03-01');
      const request = await list.answer();

      expect(router.url).toBe(`/work-orders?${name}=2026-03-01`);
      expect(request.request.params.get(name)).toBe('2026-03-01');
    });

    it('keeps the date of the address while only a part of a new one is typed, and says why', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?createdFrom=2026-03-01&page=2');

      list.typeHalfDate('Created from');
      list.input('Created from').dispatchEvent(new Event('blur'));
      await list.harness.fixture.whenStable();

      expect(router.url).toBe('/work-orders?createdFrom=2026-03-01&page=2');
      expect(list.text).toContain('Enter a full date.');
      expect(list.text).not.toContain('Enter a date from 2000 to 2100.');
    });

    it('does not send a date the API would refuse, and says why', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?page=2');

      list.enter('Created from', '0202-03-01');
      list.input('Created from').dispatchEvent(new Event('blur'));
      await list.harness.fixture.whenStable();

      expect(router.url).toBe('/work-orders?page=2');
      expect(list.text).toContain('Enter a date from 2000 to 2100.');

      list.enter('Created from', '2026-03-01');
      await list.answer();

      expect(router.url).toBe('/work-orders?createdFrom=2026-03-01');
      expect(list.text).not.toContain('Enter a date from 2000 to 2100.');
    });
  });

  describe('More filters', () => {
    const more = () => list.button('More filters');
    const dates = () =>
      list.root.querySelector(`#${more().getAttribute('aria-controls')}`) as HTMLElement;
    const isOpen = () => more().getAttribute('aria-expanded') === 'true';

    it('is a button for the six date filters and starts closed', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');

      const labels = Array.from(dates().querySelectorAll('label')).map((label) =>
        label.textContent?.trim(),
      );
      expect(labels).toEqual([
        'Created from',
        'Created to',
        'Completed from',
        'Completed to',
        'Due from',
        'Due to',
      ]);
      expect(dates().querySelectorAll('input[type="date"]')).toHaveLength(6);
      expect(isOpen()).toBe(false);
      expect(dates().hidden).toBe(true);
    });

    it('shows and hides the dates with a click', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders');

      more().click();
      await settle();
      expect(isOpen()).toBe(true);
      expect(dates().hidden).toBe(false);

      more().click();
      await settle();
      expect(isOpen()).toBe(false);
      expect(dates().hidden).toBe(true);
    });

    it.each(['completedTo=2026-04-30', 'dueFrom=2026-05-04', 'dueTo=2026-05-10'])(
      'starts open when the address has the date %s',
      async (date) => {
        list = await ListPage.show(paged([order()]), `/work-orders?${date}`);

        expect(isOpen()).toBe(true);
        expect(dates().hidden).toBe(false);
      },
    );

    it('opens when a date comes into the address later', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders');

      await router.navigateByUrl('/work-orders?dueTo=2026-05-10');
      await list.answer();

      expect(isOpen()).toBe(true);
    });

    it('stands in one row with "Overdue only" and "Clear filters"', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders');

      const row = more().parentElement;
      expect(list.button('Clear filters').parentElement).toBe(row);
      expect(row?.querySelector('mat-checkbox')?.textContent?.trim()).toBe('Overdue only');
    });
  });

  describe('Clear filters', () => {
    const isOff = () => list.button('Clear filters').getAttribute('aria-disabled') === 'true';

    it('is off when no filter is set, and does nothing then', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?sort=dueDate&page=2');
      expect(isOff()).toBe(true);

      list.button('Clear filters').click();
      await settle();

      expect(router.url).toBe('/work-orders?sort=dueDate&page=2');
    });

    it('can keep the focus while it is off, so the focus is not lost after a click', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');

      list.button('Clear filters').focus();
      list.button('Clear filters').click();
      await list.answer();

      expect(isOff()).toBe(true);
      expect(list.button('Clear filters').disabled).toBe(false);
      expect(document.activeElement).toBe(list.button('Clear filters'));
    });

    it('takes all filters away and keeps the sort and the page size', async () => {
      list = await ListPage.show(
        paged([order()]),
        `/work-orders?status=new&customerId=${BAKERY}&overdue=true&dueTo=2026-05-10` +
          '&search=pump&sort=dueDate&page=2&pageSize=50',
      );

      list.button('Clear filters').click();
      await list.answer();

      expect(router.url).toBe('/work-orders?sort=dueDate&pageSize=50');
      expect(await valueOf('Status')).toBe('');
      expect(await (await overdue()).isChecked()).toBe(false);
      expect(list.input('Due to').value).toBe('');
      expect(list.input('Search').value).toBe('');
      expect(isOff()).toBe(true);
    });
  });

  describe('the heading of the filters', () => {
    it('counts the filters that are set', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new&overdue=true&page=2');

      expect(summary()).toBe('Filters (2 active)');
    });

    it('counts the two ends of a date filter one each', async () => {
      list = await ListPage.show(
        paged([order()]),
        '/work-orders?status=new&status=assigned&dueFrom=2026-05-04&dueTo=2026-05-10',
      );

      expect(summary()).toBe('Filters (3 active)');
    });

    it('has no count when none is set', async () => {
      list = await ListPage.show();

      expect(summary()).toBe('Filters');
    });
  });

  describe('search', () => {
    it('waits for a pause in the typing and sends the text once', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?page=2');

      for (const text of ['p', 'pu', 'pum', ' pump ']) {
        list.enter('Search', text);
      }
      await settle();
      http.expectNone('/api/work-orders?search=p');
      expect(router.url).toBe('/work-orders?page=2');

      await pause();
      const request = await list.answer();

      expect(request.request.params.get('search')).toBe('pump');
      expect(router.url).toBe('/work-orders?search=pump');
    });

    it('takes 100 characters at most', async () => {
      list = await ListPage.show();

      expect(list.input('Search').maxLength).toBe(100);
    });

    it('adds one step to the history, however many pauses the typing has', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');

      for (const text of ['pu', 'pump', 'pump motor']) {
        list.enter('Search', text);
        await pause();
        await list.answer();
      }
      expect(router.url).toBe('/work-orders?status=new&search=pump%20motor');

      TestBed.inject(Location).back();
      await list.answer();

      expect(router.url).toBe('/work-orders?status=new');
    });

    it('keeps the text that is being typed when another filter changes the address', async () => {
      list = await ListPage.show();
      list.enter('Search', 'pu');
      await pause();
      await list.answer();

      list.enter('Search', 'pump');
      await list.goTo('/work-orders?status=new&search=pu');

      expect(list.input('Search').value).toBe('pump');
    });
  });

  describe('for a manager', () => {
    it('offers the active technicians', async () => {
      list = await ListPage.show();
      const technicians = await select('Technician');

      await technicians.open();
      const names = await Promise.all(
        (await technicians.getOptions()).map((option) => option.getText()),
      );

      expect(names).toEqual(['Any', 'Nora Falk', 'Timo Berg']);
    });

    it('shows a technician of the address who is not in the list, with the name from the rows', async () => {
      list = await ListPage.show(
        paged([order({ technicianId: SOMEONE, technicianName: 'Ida Roth' })]),
        `/work-orders?technicianId=${SOMEONE}`,
      );

      expect(await valueOf('Technician')).toBe('Ida Roth');
    });

    it('shows a technician of the address who is not in the list when no row has the name', async () => {
      list = await ListPage.show(paged([]), `/work-orders?technicianId=${SOMEONE}`);

      expect(await valueOf('Technician')).toBe('Technician not in the list');
    });

    it('says when the technicians could not be loaded, and the list still works', async () => {
      list = await ListPage.open('/work-orders', manager, null);
      fail(await nextRequestTo(TECHNICIANS_URL), 500);
      await list.answer();

      expect(list.text).toContain('The technicians could not be loaded.');
      expect(list.rows()).toHaveLength(1);
    });
  });

  describe('for a technician', () => {
    it('has no technician and no customer field, and asks for neither list', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders', technician);

      expect(hasField('Status')).toBe(true);
      expect(hasField('Technician')).toBe(false);
      expect(hasField('Customer')).toBe(false);
      http.expectNone(TECHNICIANS_URL);
    });

    it('does not filter by a technician in the address, because no control would show it', async () => {
      list = await ListPage.open(`/work-orders?technicianId=${NORA}&status=new`, technician);

      const request = await list.answer();

      expect(request.request.params.get('technicianId')).toBeNull();
      expect(request.request.params.get('status')).toBe('new');
      expect(summary()).toBe('Filters (1 active)');
    });
  });

  describe('the customer', () => {
    const answerCustomers = async (items: Customer[]) => {
      const request = await nextRequestTo(CUSTOMERS_URL);
      request.flush({ items, page: 1, pageSize: 10, total: items.length });
      // The panel opens a moment after its options are on the page.
      await list.harness.fixture.whenStable();
      await settle();
      await list.harness.fixture.whenStable();
      return request;
    };

    const typeCustomer = async (text: string) => {
      const field = await list.loader.getHarness(MatAutocompleteHarness);
      await field.enterText(text);
      await pause();
      return field;
    };

    it('offers the customers that match the text, archived ones too', async () => {
      list = await ListPage.show();

      const field = await typeCustomer('som');
      const request = await answerCustomers([
        customer({}),
        customer({ id: HOTEL, name: 'Hotel Sommer', isArchived: true }),
      ]);

      expect(request.request.params.get('search')).toBe('som');
      expect(request.request.params.get('includeArchived')).toBe('true');
      expect(request.request.params.get('pageSize')).toBe('10');
      const names = await Promise.all((await field.getOptions()).map((option) => option.getText()));
      expect(names).toEqual(['Bakery Sommer', 'Hotel Sommer (archived)']);
    });

    it('filters by the customer that is picked and shows it as a filter', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?page=2');
      const field = await typeCustomer('som');
      await answerCustomers([customer({ id: HOTEL, name: 'Hotel Sommer', isArchived: true })]);

      const request = await list.reloadAfter(field.selectOption({ text: /Hotel Sommer/ }));

      expect(router.url).toBe(`/work-orders?customerId=${HOTEL}`);
      expect(request.request.params.get('customerId')).toBe(HOTEL);
      expect(list.text).toContain('Customer: Hotel Sommer');
      expect(hasField('Customer')).toBe(false);
    });

    it('says when no customer matches', async () => {
      list = await ListPage.show();

      const field = await typeCustomer('xyz');
      await answerCustomers([]);

      const names = await Promise.all((await field.getOptions()).map((option) => option.getText()));
      expect(names).toEqual(['No customer matches.']);
    });

    it('says when the customers could not be loaded', async () => {
      list = await ListPage.show();

      await typeCustomer('som');
      fail(await nextRequestTo(CUSTOMERS_URL), 500);
      await list.harness.fixture.whenStable();

      expect(list.text).toContain('The customers could not be loaded.');
    });

    it('shows a customer of the address as a filter, with the name from the rows', async () => {
      list = await ListPage.show(paged([order()]), `/work-orders?customerId=${BAKERY}`);

      expect(list.text).toContain('Customer: Bakery Sommer');
      expect(summary()).toBe('Filters (1 active)');
    });

    it('loads the name for a manager, also when the list is empty', async () => {
      list = await ListPage.open(`/work-orders?customerId=${BAKERY}`, manager, staff, null);
      (await nextRequestTo(ORDERS_URL)).flush(paged([]));

      (await nextRequestTo(`${CUSTOMERS_URL}/${BAKERY}`)).flush(customer({}));
      await list.harness.fixture.whenStable();

      expect(list.text).toContain('Customer: Bakery Sommer');
      expect(list.button('Remove')).toBeTruthy();
    });

    it('shows the filter without a name when the customer can not be loaded', async () => {
      list = await ListPage.open(`/work-orders?customerId=${BAKERY}`, manager, staff, null);
      (await nextRequestTo(ORDERS_URL)).flush(paged([]));

      fail(await nextRequestTo(`${CUSTOMERS_URL}/${BAKERY}`), 404);
      await list.harness.fixture.whenStable();

      expect(list.text).toContain('One customer');
      expect(list.button('Remove')).toBeTruthy();
    });

    it('does not ask for the name as a technician, who may not look a customer up', async () => {
      list = await ListPage.show(paged([]), `/work-orders?customerId=${BAKERY}`, technician);

      http.expectNone(`${CUSTOMERS_URL}/${BAKERY}`);
      expect(list.text).toContain('One customer');
      expect(list.button('Remove')).toBeTruthy();
    });

    it('takes the customer away with Remove', async () => {
      list = await ListPage.show(paged([order()]), `/work-orders?customerId=${BAKERY}&status=new`);

      list.button('Remove').click();
      const request = await list.answer();

      expect(router.url).toBe('/work-orders?status=new');
      expect(request.request.params.get('customerId')).toBeNull();
      expect(list.text).not.toContain('Customer: Bakery Sommer');
      expect(hasField('Customer')).toBe(true);
    });

    it('shows the filter to a technician too, who can remove it', async () => {
      list = await ListPage.show(paged([order()]), `/work-orders?customerId=${BAKERY}`, technician);
      expect(list.text).toContain('Customer: Bakery Sommer');

      list.button('Remove').click();
      await list.answer();

      expect(router.url).toBe('/work-orders');
      expect(list.text).not.toContain('Customer: Bakery Sommer');
      expect(hasField('Customer')).toBe(false);
    });

    describe('keeps the focus in the filters', () => {
      const customerBox = () => list.root.querySelector('input[role="combobox"]');
      const searchBox = () => list.root.querySelector('input[type="search"]');

      it('on Remove after a customer is picked', async () => {
        list = await ListPage.show();
        const field = await typeCustomer('som');
        await answerCustomers([customer({})]);

        await list.reloadAfter(field.selectOption({ text: /Bakery Sommer/ }));

        expect(document.activeElement).toBe(list.button('Remove'));
      });

      it('in the customer box after Remove', async () => {
        list = await ListPage.show(paged([order()]), `/work-orders?customerId=${BAKERY}`);

        list.button('Remove').click();
        await list.answer();

        expect(customerBox()).toBeTruthy();
        expect(document.activeElement).toBe(customerBox());
      });

      it('in the search box after Remove for a technician, who has no customer box', async () => {
        list = await ListPage.show(
          paged([order()]),
          `/work-orders?customerId=${BAKERY}`,
          technician,
        );

        list.button('Remove').click();
        await list.answer();

        expect(document.activeElement).toBe(searchBox());
      });

      it('and leaves it alone when the Back button changes the customer', async () => {
        list = await ListPage.show(paged([order()]), '/work-orders');
        await list.goTo(`/work-orders?customerId=${BAKERY}`);

        TestBed.inject(Location).back();
        await list.answer();

        expect(customerBox()).toBeTruthy();
        expect(document.activeElement).not.toBe(customerBox());
      });
    });
  });
});
