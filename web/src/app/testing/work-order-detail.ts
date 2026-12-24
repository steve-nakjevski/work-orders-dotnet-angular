import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import { CurrentUser } from '../core/user.model';
import { AllowedAction, WorkOrder } from '../work-orders/work-order.model';
import { WorkOrderDetail } from '../work-orders/work-order-detail';
import { BlankPage, manager, nextRequestTo, ORDERS_URL, settle, startLoggedIn } from './http';
import { Page } from './page';
import { BAKERY, TIMO } from './work-order-list';

export const ORDER_ID = '5c1f0a9e-8d7c-4b6a-9f5e-4d3c2b1a0f9e';
export const LINE_ID = '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d';
export const ORDER_URL = `${ORDERS_URL}/${ORDER_ID}`;
export const STATUS_URL = `${ORDER_URL}/status`;
export const ASSIGNEE_URL = `${ORDER_URL}/assignee`;
export const NOTES_URL = `${ORDER_URL}/notes`;
export const LINES_URL = `${ORDER_URL}/lines`;
export const LINE_URL = `${LINES_URL}/${LINE_ID}`;

export const STALE = { code: 'work_order.stale_version', detail: 'Someone else changed it.' };

export const allowed = (...names: string[]): AllowedAction[] =>
  names.map((action) => ({ action, commentRequired: false }));

export const detail = (changes: Partial<WorkOrder> = {}): WorkOrder => ({
  id: ORDER_ID,
  number: 'WO-000123',
  title: 'Washing machine does not drain',
  description: 'Water stays in the drum after the programme.',
  appliance: 'Washing machine WM 500',
  priority: 'high',
  status: 'inProgress',
  dueDate: '2026-03-29',
  isOverdue: false,
  createdAt: '2026-03-10T09:00:00Z',
  createdByName: 'Mara Lind',
  completedAt: null,
  version: 7,
  customer: {
    id: BAKERY,
    name: 'Bakery Sommer',
    phone: '030 555 01 01',
    email: 'office@bakery-sommer.example.com',
    address: 'Lindenweg 4, Berlin',
    isArchived: false,
  },
  technician: { id: TIMO, displayName: 'Timo Berg' },
  lines: [
    {
      id: LINE_ID,
      kind: 'labour',
      description: 'Clean the drain pump',
      quantity: 1.5,
      unitPrice: 60,
      total: 90,
    },
  ],
  labourTotal: 90,
  partsTotal: 0,
  total: 90,
  notes: [
    {
      id: 'n1',
      text: 'Pump is blocked.',
      authorName: 'Timo Berg',
      createdAt: '2026-03-12T12:30:00Z',
    },
  ],
  history: [
    {
      id: 'h1',
      action: 'create',
      fromStatus: null,
      toStatus: 'new',
      fromTechnicianName: null,
      toTechnicianName: null,
      comment: null,
      changedByName: 'Mara Lind',
      changedAt: '2026-03-10T09:00:00Z',
    },
    {
      id: 'h2',
      action: 'assign',
      fromStatus: 'new',
      toStatus: 'assigned',
      fromTechnicianName: null,
      toTechnicianName: 'Timo Berg',
      comment: null,
      changedByName: 'Mara Lind',
      changedAt: '2026-03-11T08:15:00Z',
    },
  ],
  allowedActions: [],
  ...changes,
});

export function provideDetailPage(): (Provider | EnvironmentProviders)[] {
  return [
    provideApi(),
    provideHttpClientTesting(),
    provideRouter([
      { path: 'login', component: BlankPage },
      { path: 'work-orders', component: BlankPage },
      { path: 'work-orders/:id', component: WorkOrderDetail },
    ]),
    // A closed dialog is gone at once, and a test doesn't wait for it to fade.
    { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
  ];
}

/** The details page in a test. */
export class DetailPage extends Page {
  /** The dialog that is open over the page. */
  readonly dialog: Page;
  /** Finds Material parts in the page and in a dialog. */
  readonly loader: HarnessLoader;

  private constructor(readonly harness: RouterTestingHarness) {
    super(harness.fixture);
    this.dialog = new Page(harness.fixture, () =>
      document.querySelector<HTMLElement>('mat-dialog-container'),
    );
    this.loader = TestbedHarnessEnvironment.documentRootLoader(harness.fixture);
  }

  /** Opens the page and leaves its request for the order open. */
  static async open(user: CurrentUser = manager): Promise<DetailPage> {
    await startLoggedIn(user);
    return new DetailPage(await RouterTestingHarness.create(`/work-orders/${ORDER_ID}`));
  }

  /** Opens the page with this order on it. */
  static async show(order: WorkOrder = detail(), user: CurrentUser = manager): Promise<DetailPage> {
    const page = await DetailPage.open(user);
    await page.answer(ORDER_URL, order);
    return page;
  }

  /** Answers the open request to this address and lets the page take the answer in. */
  async answer(url: string, order: WorkOrder): Promise<TestRequest> {
    const request = await nextRequestTo(url);
    request.flush(order);
    await this.rest();
    return request;
  }

  async refuse(url: string, status: number, body: object | null = null): Promise<TestRequest> {
    const request = await nextRequestTo(url);
    request.flush(body, { status, statusText: 'Error' });
    await this.rest();
    return request;
  }

  /** The page takes an answer in a moment after it arrives, so a test lets that moment pass. */
  async rest(): Promise<void> {
    await settle();
    await this.harness.fixture.whenStable();
  }

  /** The buttons of the action row, in their order. */
  actions(): string[] {
    return Array.from(this.root.querySelectorAll('.actions button')).map(
      (button) => button.textContent?.trim() ?? '',
    );
  }

  section(heading: string): Page {
    return new Page(this.harness.fixture, () => {
      const headings = Array.from(this.root.querySelectorAll('h2'));
      const match = headings.find((item) => item.textContent?.trim() === heading);
      return match?.closest('section') ?? null;
    });
  }
}
