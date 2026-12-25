import { TestBed } from '@angular/core/testing';
import { MatPaginatorHarness } from '@angular/material/paginator/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { Router } from '@angular/router';
import { technician } from '../testing/http';
import {
  ListPage,
  order,
  paged,
  provideListPage,
  provideNarrowScreen,
} from '../testing/work-order-list';

describe('WorkOrderList on a narrow screen', () => {
  let router: Router;
  let list: ListPage;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideListPage(), provideNarrowScreen()] });
    router = TestBed.inject(Router);
  });

  const filters = () => list.root.querySelector('details') as HTMLDetailsElement;
  const sort = () => list.loader.getHarness(MatSelectHarness.with({ ancestor: '.sort' }));

  it('shows each order as a card with the data of a row', async () => {
    list = await ListPage.show(
      paged([
        order({ dueDate: '2026-03-17', isOverdue: true }),
        order({ id: 'b', number: 'WO-000124' }),
      ]),
    );

    expect(list.root.querySelector('table')).toBeNull();
    expect(list.cards()).toHaveLength(2);
    expect(list.cards()[0]).toEqual([
      'WO-000123',
      'In progress',
      'Washing machine does not drain',
      'Customer',
      'Bakery Sommer',
      'Technician',
      'TBTimo Berg',
      'Priority',
      'High',
      'Due date',
      'Mar 17 3 days late',
      'Created',
      'Mar 10',
    ]);
    expect(list.cards()[1]).toContain('Mar 29');
  });

  it('says in amber that an order is due tomorrow', async () => {
    list = await ListPage.show(paged([order({ dueDate: '2026-03-21', isDueSoon: true })]));

    expect(list.cards()[0]).toContain('Mar 21 Due tomorrow');
    expect(list.root.querySelector('.cards .due-soon')?.textContent).toBe('Due tomorrow');
  });

  it('shows the year of a date that is not in the year of the server', async () => {
    list = await ListPage.show(paged([order({ dueDate: '2027-01-05' })]));

    expect(list.cards()[0]).toContain('Jan 5, 2027');
  });

  it('links the number of a card to the details of the order', async () => {
    list = await ListPage.show(paged([order()]));

    expect(list.link('WO-000123').getAttribute('href')).toBe(`/work-orders/${order().id}`);
  });

  it('says when an order has no technician and leaves a missing due date out', async () => {
    list = await ListPage.show(
      paged([order({ technicianId: null, technicianName: null, dueDate: null })]),
    );

    expect(list.cards()[0]).toContain('Not assigned');
    expect(list.cards()[0]).not.toContain('Due date');
  });

  it('has no technician row for a technician', async () => {
    list = await ListPage.show(paged([order()]), '/work-orders', technician);

    expect(list.cards()[0]).not.toContain('Technician');
    expect(list.cards()[0]).not.toContain('Timo Berg');
    expect(list.cards()[0]).toContain('Customer');
  });

  it('turns the pages like the table does', async () => {
    list = await ListPage.show(paged([order()], { total: 60 }));
    const paginator = await list.loader.getHarness(MatPaginatorHarness);

    await list.reloadAfter(paginator.goToNextPage());

    expect(router.url).toBe('/work-orders?page=2');
  });

  describe('the sort', () => {
    it('is a field, because cards have no column headers', async () => {
      list = await ListPage.show();

      expect(await (await sort()).getValueText()).toBe('Number, highest first');
    });

    it('shows the sort of the address', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?sort=dueDate&direction=asc');

      expect(await (await sort()).getValueText()).toBe('Due date, earliest first');
    });

    it('writes a choice to the address and starts at the first page', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new&page=3');

      const request = await list.reloadAfter(
        (await sort()).clickOptions({ text: 'Priority, highest first' }),
      );

      expect(router.url).toBe('/work-orders?status=new&sort=priority');
      expect(request.request.params.get('sort')).toBe('priority');
      expect(request.request.params.get('direction')).toBeNull();
    });

    it('offers both directions of every sort', async () => {
      list = await ListPage.show();
      const field = await sort();

      await field.open();
      const names = await Promise.all((await field.getOptions()).map((option) => option.getText()));

      expect(names).toEqual([
        'Number, highest first',
        'Number, lowest first',
        'Priority, highest first',
        'Priority, lowest first',
        'Due date, earliest first',
        'Due date, latest first',
        'Created, newest first',
        'Created, oldest first',
      ]);
    });
  });

  describe('the filters', () => {
    it('start closed to leave the screen to the orders', async () => {
      list = await ListPage.show();

      expect(filters().open).toBe(false);
    });

    it('start open when the address has a filter, so the user sees what limits the list', async () => {
      list = await ListPage.show(paged([order()]), '/work-orders?status=new');

      expect(filters().open).toBe(true);
    });
  });
});
