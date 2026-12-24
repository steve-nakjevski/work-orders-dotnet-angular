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
import { Paged } from '../core/paged.model';
import { CurrentUser } from '../core/user.model';
import { Technician, WorkOrderListItem } from '../work-orders/work-order.model';
import { WorkOrderList } from '../work-orders/work-order-list';
import {
  BlankPage,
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

export const staff: Technician[] = [
  { id: NORA, displayName: 'Nora Falk' },
  { id: TIMO, displayName: 'Timo Berg' },
];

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
  createdAt: '2026-03-10T09:00:00Z',
  completedAt: null,
  ...changes,
});

export const paged = (
  items: WorkOrderListItem[],
  changes: Partial<Paged<WorkOrderListItem>> = {},
): Paged<WorkOrderListItem> => ({ items, page: 1, pageSize: 25, total: items.length, ...changes });

export function provideListPage(): (Provider | EnvironmentProviders)[] {
  return [
    provideApi(),
    provideHttpClientTesting(),
    provideRouter([
      { path: 'login', component: BlankPage },
      { path: 'work-orders', component: WorkOrderList },
    ]),
  ];
}

/** A test has no screen. This says that the screen is as narrow as a phone. */
export function provideNarrowScreen(): Provider {
  return {
    provide: BreakpointObserver,
    useValue: { observe: () => of({ matches: true, breakpoints: {} }) },
  };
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
   * technicians. Pass null as the answer to leave that request open too.
   */
  static async open(
    url = '/work-orders',
    user: CurrentUser = manager,
    technicians: Technician[] | null = staff,
  ): Promise<ListPage> {
    await startLoggedIn(user);
    // The app does this when it starts. Without it the Back button changes the address in a test
    // and the router never hears of it.
    TestBed.inject(Router).setUpLocationChangeListener();
    const list = new ListPage(await RouterTestingHarness.create(url));
    if (user.role === 'manager' && technicians) {
      (await nextRequestTo(TECHNICIANS_URL)).flush(technicians);
    }
    return list;
  }

  /** Opens the list and answers its first request for orders. */
  static async show(
    result: Paged<WorkOrderListItem> = paged([order()]),
    url = '/work-orders',
    user: CurrentUser = manager,
  ): Promise<ListPage> {
    const list = await ListPage.open(url, user);
    await list.answer(result);
    return list;
  }

  async answer(result: Paged<WorkOrderListItem> = paged([order()])): Promise<TestRequest> {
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

  async goTo(url: string): Promise<TestRequest> {
    await this.harness.navigateByUrl(url);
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
      this.root.querySelectorAll('.message[role="status"], .message [role="status"]'),
    ).map((item) => textOf(item));
  }
}

const textOf = (element: Element) => (element.textContent ?? '').replace(/\s+/g, ' ').trim();
