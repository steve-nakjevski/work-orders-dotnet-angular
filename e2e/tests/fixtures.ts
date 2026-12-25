import { test as base, expect, type APIRequestContext, type Page } from '@playwright/test';

export type Role = 'manager' | 'technician';

/** The sample logins. The technician is Jonas Weber. */
export const logins: Record<Role, string> = {
  manager: 'manager@example.com',
  technician: 'technician@example.com',
};

export const password = 'Demo-1234';

/** Where the login of a role is kept between the tests. */
export const loginFile = (role: Role) => `.auth/${role}.json`;

/** The browser writes this for every request that fails, with the address at the end. */
export const failedRequest = (status: number, address: string) =>
  new RegExp(`status of ${status} .*${address}`);

export interface Order {
  id: string;
  title: string;
}

/**
 * Makes the data a test needs, over the API as the manager. The orders have no due date, because the
 * dashboard test counts the sample orders that have one.
 */
export class Shop {
  constructor(private readonly api: APIRequestContext) {}

  /** A title that no other test and no earlier run has. */
  unique(text: string): string {
    return `${text} ${Date.now().toString(36)}${Math.floor(Math.random() * 1_000_000)}`;
  }

  async newCustomer(): Promise<{ id: string; name: string }> {
    const name = this.unique('Bakery');
    const customer = await this.send('post', '/api/customers', {
      name,
      phone: '030 5550 100',
      email: 'office@bakery.example.com',
      address: 'Marktplatz 1, Berlin',
    });
    return { id: customer.id, name };
  }

  /** A new order of an own customer, assigned when a technician is named. */
  async newOrder(technicianName?: string): Promise<Order> {
    const customer = await this.newCustomer();
    const title = this.unique('Oven does not heat');
    const order = await this.send('post', '/api/work-orders', {
      customerId: customer.id,
      title,
      description: null,
      appliance: 'Oven',
      priority: 'normal',
      dueDate: null,
    });

    if (technicianName) {
      const technicians: { id: string; displayName: string }[] = await this.get('/api/technicians');
      const technician = technicians.find((one) => one.displayName === technicianName);
      expect(technician, `the sample technician ${technicianName}`).toBeTruthy();
      await this.send('put', `/api/work-orders/${order.id}/assignee`, {
        technicianId: technician!.id,
        version: order.version,
      });
    }

    return { id: order.id, title };
  }

  private async get(address: string) {
    const response = await this.api.get(address);
    expect(response.status(), `GET ${address}`).toBe(200);
    return response.json();
  }

  private async send(method: 'post' | 'put', address: string, data: unknown) {
    // A change needs the antiforgery token: the cookie from this address, sent back as a header.
    await this.api.get('/api/auth/antiforgery');
    const cookies = (await this.api.storageState()).cookies;
    const token = cookies.find((cookie) => cookie.name === 'XSRF-TOKEN')?.value ?? '';

    const response = await this.api[method](address, { data, headers: { 'X-XSRF-TOKEN': token } });
    expect(response.ok(), `${method} ${address} answered ${response.status()}`).toBe(true);
    return response.json();
  }
}

interface Fixtures {
  /** Every error in the browser console fails the test, unless the test names it here first. */
  expectConsoleError: (pattern: RegExp) => void;
  /** A page in a browser of its own, logged in with the saved login of the role. */
  openAs: (role: Role) => Promise<Page>;
  shop: Shop;
}

interface Internal {
  consoleErrors: { watch: (page: Page) => void; expected: RegExp[] };
}

export const test = base.extend<Fixtures & Internal>({
  consoleErrors: [
    async ({}, use) => {
      const seen: string[] = [];
      const expected: RegExp[] = [];
      const watch = (page: Page) => {
        page.on('console', (message) => {
          if (message.type() === 'error') {
            seen.push(`${message.text()} ${message.location().url}`);
          }
        });
        page.on('pageerror', (error) => seen.push(error.message));
      };

      await use({ watch, expected });

      const unexpected = seen.filter((error) => !expected.some((pattern) => pattern.test(error)));
      expect(unexpected, 'errors in the browser console').toEqual([]);
    },
    { auto: true },
  ],

  expectConsoleError: async ({ consoleErrors }, use) => {
    await use((pattern) => consoleErrors.expected.push(pattern));
  },

  // The page of a test without a login.
  page: async ({ page, consoleErrors }, use) => {
    consoleErrors.watch(page);
    await use(page);
  },

  openAs: async ({ browser, consoleErrors }, use) => {
    const contexts: { close: () => Promise<void> }[] = [];

    await use(async (role) => {
      const context = await browser.newContext({ storageState: loginFile(role) });
      contexts.push(context);
      const page = await context.newPage();
      consoleErrors.watch(page);
      return page;
    });

    await Promise.all(contexts.map((context) => context.close()));
  },

  shop: async ({ playwright, baseURL }, use) => {
    const api = await playwright.request.newContext({
      baseURL,
      storageState: loginFile('manager'),
    });
    await use(new Shop(api));
    await api.dispose();
  },
});

export { expect };

/** The status in the head of the order page. */
export const statusOf = (page: Page) => page.locator('header app-status-label');
