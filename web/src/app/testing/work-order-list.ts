import { BreakpointObserver } from '@angular/cdk/layout';
import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { provideApi } from '../core/api';
import { CurrentUser } from '../core/user.model';
import { Customer } from '../customers/customer.model';
import {
  Technician,
  WorkOrderListItem,
  WorkOrderListResult,
} from '../work-orders/work-order.model';
import { WorkOrderList } from '../work-orders/work-order-list';
import {
  BlankPage,
  CUSTOMERS_URL,
  manager,
  nextRequestTo,
  ORDERS_URL,
  startLoggedIn,
  TECHNICIANS_URL,
} from './http';
import { Page } from './page';

export const TIMO = '0b6f4c1e-2a3d-4e5f-8a9b-0c1d2e3f4a5b';
export const NORA = '3c9d5e7f-1a2b-4c3d-8e9f-a0b1c2d3e4f5';
export const BAKERY = '7d1e2f3a-4b5c-4d6e-9f8a-1b2c3d4e5f6a';

/** The day at the company in the answers of the list. */
export const TODAY = '2026-03-20';

export const staff: Technician[] = [
  { id: NORA, displayName: 'Nora Falk' },
  { id: TIMO, displayName: 'Timo Berg' },
];

export const bakery: Customer = {
  id: BAKERY,
  name: 'Bakery Sommer',
  phone: '030 555 01 01',
  email: null,
  address: null,
  isArchived: false,
};

export const order = (changes: Partial<WorkOrderListItem> = {}): WorkOrderListItem => ({
  id: '5c1f0a9e-8d7c-4b6a-9f5e-4d3c2b1a0f9e',
  number: 'WO-000123',
  title: 'Washing machine does not drain',
  customerId: BAKERY,
  customerName: 'Bakery Sommer',
  technicianId: TIMO,
  technicianName: 'Timo Berg',
  priority: 'high',
  status: 'inProgress',
  dueDate: '2026-03-29',
  isOverdue: false,
  isDueSoon: false,
  createdAt: '2026-03-10T09:00:00Z',
  completedAt: null,
  ...changes,
});

export const paged = (
  items: WorkOrderListItem[],
  changes: Partial<WorkOrderListResult> = {},
): WorkOrderListResult => ({
  items,
  page: 1,
  pageSize: 25,
  total: items.length,
  today: TODAY,
  ...changes,
});

/** A test has no screen, so it says how wide the screen is. */
const screen = (narrow: boolean): Provider => ({
  provide: BreakpointObserver,
  useValue: { observe: () => of({ matches: narrow, breakpoints: {} }) },
});

/** The screen is wide enough for the table, unless a test says that it is narrow. */
export function provideListPage(): (Provider | EnvironmentProviders)[] {
  return [
    screen(false),
    provideApi(),
    provideHttpClientTesting(),
    provideRouter([
      { path: 'login', component: BlankPage },
      { path: 'work-orders', component: WorkOrderList },
    ]),
  ];
}

/** Says that the screen is as narrow as a phone. It goes after the providers of the list. */
export function provideNarrowScreen(): Provider {
  return screen(true);
}

/** The list in a test. It opens through the router, because its filters live in the address. */
export class ListPage extends Page {
  readonly loader: HarnessLoader;

  private constructor(readonly harness: RouterTestingHarness) {
    super(harness.fixture);
    this.loader = TestbedHarnessEnvironment.loader(harness.fixture);
  }

  /**
   * Opens the list and leaves its request for orders open. A manager's page also asks for the
   * technicians, and for the customer when the address names one. Pass null as an answer to
   * leave that request open too.
   */
  static async open(
    url = '/work-orders',
    user: CurrentUser = manager,
    technicians: Technician[] | null = staff,
    customer: Customer | null = bakery,
  ): Promise<ListPage> {
    await startLoggedIn(user);
    // The app does this when it starts. Without it the Back button changes the address in a test
    // and the router never hears of it.
    TestBed.inject(Router).setUpLocationChangeListener();
    const list = new ListPage(await RouterTestingHarness.create(url));
    if (user.role === 'manager' && technicians) {
      (await nextRequestTo(TECHNICIANS_URL)).flush(technicians);
    }
    if (user.role === 'manager' && customer) {
      await answerCustomerOf(url, customer);
    }
    return list;
  }

  /** Opens the list and answers its first request for orders. */
  static async show(
    result: WorkOrderListResult = paged([order()]),
    url = '/work-orders',
    user: CurrentUser = manager,
  ): Promise<ListPage> {
    const list = await ListPage.open(url, user);
    await list.answer(result);
    return list;
  }

  async answer(result: WorkOrderListResult = paged([order()])): Promise<TestRequest> {
    const request = await nextRequestTo(ORDERS_URL);
    request.flush(result);
    await this.harness.fixture.whenStable();
    return request;
  }

  /**
   * A harness only returns when the page is at rest, and it is not while a request is open.
   * So the request that an action starts is answered before the action is awaited.
   */
  async reloadAfter(action: Promise<unknown>): Promise<TestRequest> {
    const request = await nextRequestTo(ORDERS_URL);
    request.flush(paged([order()]));
    await action;
    return request;
  }

  /** Goes to another address as a manager, whose page looks up a customer the address names. */
  async goTo(url: string): Promise<TestRequest> {
    await this.harness.navigateByUrl(url);
    await answerCustomerOf(url, bakery);
    return this.answer();
  }

  rows(): string[][] {
    return Array.from(this.root.querySelectorAll('tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell)),
    );
  }

  /** The texts of each card, which a narrow screen shows in place of a row. */
  cards(): string[][] {
    return Array.from(this.root.querySelectorAll('.cards > li')).map((card) =>
      Array.from(card.querySelectorAll('.number, app-status-label, .title, dt, dd')).map((part) =>
        textOf(part),
      ),
    );
  }

  /** What the page says in place of the table. */
  messages(): string[] {
    return Array.from(
      this.root.querySelectorAll(
        '.message [role="status"], app-loading [role="status"], app-empty [role="status"]',
      ),
    ).map((item) => textOf(item));
  }

  /** The picture, the sentence and the button of a list without orders. */
  empty(): Page {
    return new Page(this.harness.fixture, () => this.root.querySelector('app-empty'));
  }
}

async function answerCustomerOf(url: string, customer: Customer): Promise<void> {
  const id = new URLSearchParams(url.split('?')[1]).get('customerId');
  if (id) {
    (await nextRequestTo(`${CUSTOMERS_URL}/${id}`)).flush(customer);
  }
}

const textOf = (element: Element) => (element.textContent ?? '').replace(/\s+/g, ' ').trim();
