import { HttpParams } from '@angular/common/http';
import { Paged } from '../app/core/paged.model';
import { Customer } from '../app/customers/customer.model';
import { DashboardNumbers } from '../app/dashboard/dashboard.model';
import { MonthlyReport } from '../app/reports/report.model';
import { STATUSES, WorkOrder, WorkOrderListItem } from '../app/work-orders/work-order.model';
import table from '../../../tests/allowed-actions.json';
import { Answer, MemoryApi } from './memory-api';
import { Data, idOf, sampleData } from './sample-data';

const MANAGER = 'manager@example.com';
const TECHNICIAN = 'technician@example.com';
const JONAS = idOf('user', 3);
const OTHER_TECHNICIAN = idOf('user', 4);
const NOBODY = '99999999-0000-4000-8000-000000000000';

type OrderList = Paged<WorkOrderListItem>;

describe('MemoryApi', () => {
  let now: Date;
  let data: Data;
  let api: MemoryApi;

  const start = (moment: string) => {
    now = new Date(moment);
    data = sampleData(now);
    api = new MemoryApi(data, { userId: null }, () => now);
  };

  beforeEach(() => {
    start('2026-06-15T10:00:00Z');
    enter(MANAGER);
  });

  function send(method: string, path: string, body?: unknown): Answer {
    const [address, query = ''] = path.split('?');
    return api.answer(method, `/api${address}`, new HttpParams({ fromString: query }), body);
  }

  function enter(email: string): void {
    expect(send('POST', '/auth/login', { email, password: '' }).status).toBe(200);
  }

  const get = <T>(path: string) => send('GET', path).body as T;
  const list = (query = '') => get<OrderList>(`/work-orders?pageSize=100&${query}`);

  /** An order for the test, in this status and assigned to this technician. */
  function orderIn(status: WorkOrder['status'], technicianId: string | null = JONAS) {
    const order = data.orders.find((one) => one.status === status)!;
    order.technicianId = status === 'new' ? null : technicianId;
    return order;
  }

  const newOrder = () => ({
    customerId: data.customers.find((customer) => !customer.isArchived)!.id,
    title: ' Oven stays cold ',
    description: ' ',
    appliance: 'Oven X1',
    priority: 'high',
    dueDate: '2026-06-20',
  });

  describe('login', () => {
    it('knows the two users of the buttons and nobody else', () => {
      expect(get('/auth/me')).toEqual({
        id: idOf('user', 2),
        displayName: 'Maria Keller',
        role: 'manager',
      });
      expect(send('POST', '/auth/login', { email: 'x@example.com' }).status).toBe(401);
    });

    it('knows no other addresses, and says it without a text', () => {
      expect(send('GET', '/nothing')).toEqual({
        status: 404,
        body: { code: 'request.not_found', status: 404 },
      });
      expect(send('GET', '/customers/abc').body).not.toHaveProperty('detail');
    });

    it('refuses every address after the logout', () => {
      expect(send('POST', '/auth/logout').status).toBe(204);

      for (const path of ['/auth/me', '/work-orders', '/dashboard', '/customers']) {
        expect(send('GET', path)).toMatchObject({
          status: 401,
          body: { code: 'auth.not_logged_in' },
        });
      }
    });

    it('refuses the pages of a manager to a technician, before it looks at the fields', () => {
      enter(TECHNICIAN);

      for (const [method, path] of [
        ['GET', '/customers'],
        ['POST', '/customers'],
        ['GET', '/technicians'],
        ['POST', '/work-orders'],
        ['GET', '/reports/monthly?year=1'],
      ]) {
        expect(send(method, path, {}), path).toMatchObject({
          status: 403,
          body: { code: 'auth.forbidden' },
        });
      }
    });
  });

  describe('status rules', () => {
    // What each action asks of the API, apart from the version.
    const requests: Record<string, (id: string) => [string, string, object]> = {
      edit: (id) => ['PUT', `/work-orders/${id}`, { ...newOrder(), customerId: customerOf(id) }],
      changeCustomer: (id) => [
        'PUT',
        `/work-orders/${id}`,
        { ...newOrder(), customerId: otherCustomer(id) },
      ],
      assign: (id) => ['PUT', `/work-orders/${id}/assignee`, { technicianId: idOf('user', 5) }],
      reassign: (id) => ['PUT', `/work-orders/${id}/assignee`, { technicianId: idOf('user', 5) }],
      unassign: (id) => ['PUT', `/work-orders/${id}/assignee`, { technicianId: null }],
      addNote: (id) => ['POST', `/work-orders/${id}/notes`, { text: 'Called the customer.' }],
      editLines: (id) => [
        'POST',
        `/work-orders/${id}/lines`,
        { kind: 'labour', description: 'Repair', quantity: 1, unitPrice: 60 },
      ],
      ...Object.fromEntries(
        ['start', 'waitForParts', 'resume', 'complete', 'reopen', 'close', 'cancel'].map(
          (action) => [
            action,
            (id: string) => ['POST', `/work-orders/${id}/status`, { action, comment: 'Reason' }],
          ],
        ),
      ),
    };

    const customerOf = (id: string) => data.orders.find((order) => order.id === id)!.customerId;
    const otherCustomer = (id: string) =>
      data.customers.find((one) => !one.isArchived && one.id !== customerOf(id))!.id;

    it.each(
      STATUSES.flatMap((status) =>
        (['manager', 'assignedTechnician'] as const).map((actor) => ({ status, actor })),
      ).filter(({ status, actor }) => status !== 'new' || actor === 'manager'),
    )('answers for $status and $actor as the table says', ({ status, actor }) => {
      const allowed: string[] = table.allowed[status][actor];

      for (const [action, request] of Object.entries(requests)) {
        start('2026-06-15T10:00:00Z');
        enter(actor === 'manager' ? MANAGER : TECHNICIAN);
        const { id, version, lines } = orderIn(status);
        if (lines.length === 0) {
          lines.push({
            id: idOf('line', 999_999),
            kind: 'labour',
            description: 'Repair',
            quantity: 1,
            unitPrice: 1,
          });
        }

        const { allowedActions } = get<WorkOrder>(`/work-orders/${id}`);
        expect(allowedActions.map((one) => one.action).sort()).toEqual([...allowed].sort());

        // One address assigns and reassigns, so it is refused only when neither is allowed.
        const isAllowed =
          action === 'assign' || action === 'reassign'
            ? allowed.includes('assign') || allowed.includes('reassign')
            : allowed.includes(action);
        const [method, path, body] = request(id);
        const answer = send(method, path, { ...body, version });

        expect(answer.status, `${action} on ${status} by ${actor}`).toBeOneOf(
          isAllowed ? [200] : [403, 409],
        );
      }
    });
  });

  describe('an order of someone else', () => {
    it('is not found for a technician, for reading and for every change', () => {
      const { id, version } = orderIn('inProgress', OTHER_TECHNICIAN);
      enter(TECHNICIAN);

      for (const [method, path, body] of [
        ['GET', '', undefined],
        ['PUT', '', { ...newOrder(), version }],
        ['PUT', '/assignee', { technicianId: null, version }],
        ['POST', '/status', { action: 'complete', version }],
        ['POST', '/notes', { text: 'Hello' }],
        [
          'POST',
          '/lines',
          { kind: 'part', description: 'Pump', quantity: 1, unitPrice: 1, version },
        ],
      ] as const) {
        expect(send(method, `/work-orders/${id}${path}`, body), `${method} ${path}`).toEqual({
          status: 404,
          body: {
            status: 404,
            code: 'request.not_found',
            detail: 'Nothing is at this address.',
          },
        });
      }
      expect(send('GET', `/work-orders/${NOBODY}`).status).toBe(404);
    });

    it('is not in the list or in the numbers of a technician', () => {
      enter(TECHNICIAN);
      const mine = data.orders.filter((order) => order.technicianId === JONAS);

      const found = list();

      expect(found.total).toBe(mine.length);
      expect(found.items.every((order) => order.technicianId === JONAS)).toBe(true);
      expect(get<DashboardNumbers>('/dashboard').open).toContainEqual({ status: 'new', count: 0 });
    });

    it('hides the email of the customer from a technician', () => {
      const order = data.orders.find(
        (one) =>
          one.technicianId === JONAS &&
          data.customers.find((customer) => customer.id === one.customerId)!.email,
      )!;
      expect(get<WorkOrder>(`/work-orders/${order.id}`).customer.email).not.toBeNull();

      enter(TECHNICIAN);

      expect(get<WorkOrder>(`/work-orders/${order.id}`).customer.email).toBeNull();
    });
  });

  describe('list', () => {
    it('starts with the highest number, in pages of 25', () => {
      const first = get<OrderList>('/work-orders');
      const second = get<OrderList>('/work-orders?page=2');

      expect(first).toMatchObject({ page: 1, pageSize: 25, total: 300 });
      expect(first.items[0].number).toBe('WO-000300');
      expect(first.items).toHaveLength(25);
      expect(second.items[0].number).toBe('WO-000275');
      expect(get<OrderList>('/work-orders?page=99').items).toEqual([]);
    });

    it('filters by status, priority, technician and customer together', () => {
      const wanted = data.orders.find((order) => order.status === 'closed')!;

      const found = list(
        `status=closed&status=new&priority=${wanted.priority}` +
          `&technicianId=${wanted.technicianId}&customerId=${wanted.customerId}`,
      );

      expect(found.items.map((order) => order.id)).toContain(wanted.id);
      for (const order of found.items) {
        expect(order).toMatchObject({
          status: 'closed',
          priority: wanted.priority,
          technicianId: wanted.technicianId,
          customerId: wanted.customerId,
        });
      }
    });

    it('searches in the number, the title and the name of the customer', () => {
      const [order] = data.orders;
      order.title = 'Hums at NIGHT';
      const { name } = data.customers.find((customer) => customer.id === order.customerId)!;

      expect(list('search=wo-000001').items.map((one) => one.id)).toEqual([order.id]);
      expect(list('search=%20at%20night%20').items.map((one) => one.id)).toEqual([order.id]);
      expect(
        list(`search=${encodeURIComponent(name.toUpperCase())}`).items.every(
          (one) => one.customerName === name,
        ),
      ).toBe(true);
      expect(list('search=%25').total).toBe(0);
    });

    it.each(['asc', 'desc'])('puts orders without a due date last, %s', (direction) => {
      const days = [1, 2, 3].flatMap((page) =>
        list(`sort=dueDate&direction=${direction}&page=${page}`).items.map((one) => one.dueDate),
      );
      const given = days.filter((day) => day !== null);

      expect(days.slice(0, given.length)).toEqual(given);
      expect(given).toEqual(direction === 'asc' ? [...given].sort() : [...given].sort().reverse());
    });

    it('sorts the priorities by weight and equal ones by number', () => {
      const items = list('sort=priority&direction=desc').items;

      expect(items[0].priority).toBe('urgent');
      const urgent = items.filter((one) => one.priority === 'urgent').map((one) => one.number);
      expect(urgent).toEqual([...urgent].sort().reverse());
    });

    it('uses the days of the company in the date filters', () => {
      const [first, second] = data.orders;
      // In Berlin it is already the 11th at 22:00 UTC, and still the 11th at 21:59 UTC a day later.
      first.createdAt = new Date('2026-06-10T22:00:00Z');
      second.createdAt = new Date('2026-06-11T22:00:00Z');

      const numbers = list('createdFrom=2026-06-11&createdTo=2026-06-11').items.map(
        (one) => one.number,
      );

      expect(numbers).toContain('WO-000001');
      expect(numbers).not.toContain('WO-000002');
    });

    it('filters by the due date with both days included, and with one end only', () => {
      const days = ['2026-06-01', '2026-06-02', '2026-06-03', '2026-06-04'];
      data.orders = data.orders.slice(0, days.length);
      days.forEach((day, index) => {
        data.orders[index].dueDate = day;
      });
      const numbers = (filter: string) =>
        list(`${filter}&sort=dueDate&direction=asc`).items.map((one) => one.number);

      expect(numbers('dueFrom=2026-06-02&dueTo=2026-06-03')).toEqual(['WO-000002', 'WO-000003']);
      expect(numbers('dueFrom=2026-06-02&dueTo=2026-06-02')).toEqual(['WO-000002']);
      expect(numbers('dueFrom=2026-06-03')).toEqual(['WO-000003', 'WO-000004']);
      expect(numbers('dueTo=2026-06-02')).toEqual(['WO-000001', 'WO-000002']);
    });

    it.each(['dueFrom=2026-06-01', 'dueTo=2026-06-30', 'dueFrom=2026-06-01&dueTo=2026-06-30'])(
      'leaves out an order without a due date for %s',
      (filter) => {
        const [due, open] = data.orders;
        due.dueDate = '2026-06-15';
        open.dueDate = null;
        data.orders = [due, open];

        expect(list(filter).items.map((one) => one.id)).toEqual([due.id]);
      },
    );

    it('takes every status in the due date filter, and works with the status filter', () => {
      const started = orderIn('inProgress');
      const completed = orderIn('completed');
      const cancelled = orderIn('cancelled');
      data.orders = [started, completed, cancelled];
      for (const order of data.orders) {
        order.dueDate = '2026-06-02';
      }
      const ids = (filter: string) =>
        list(`dueFrom=2026-06-02&dueTo=2026-06-02&${filter}`).items.map((one) => one.id);

      expect(ids('').sort()).toEqual([started.id, completed.id, cancelled.id].sort());
      expect(ids('status=inProgress')).toEqual([started.id]);
    });

    it('gives a technician only their own orders in the due date filter', () => {
      const mine = orderIn('assigned');
      const other = orderIn('inProgress', OTHER_TECHNICIAN);
      data.orders = [mine, other];
      for (const order of data.orders) {
        order.dueDate = '2026-06-02';
      }
      enter(TECHNICIAN);

      expect(list('dueFrom=2026-06-02&dueTo=2026-06-02').items.map((one) => one.id)).toEqual([
        mine.id,
      ]);
    });

    it('calls an order overdue from midnight at the company', () => {
      const order = orderIn('inProgress');
      order.dueDate = '2026-06-15';
      const isOverdue = () => get<WorkOrder>(`/work-orders/${order.id}`).isOverdue;

      now = new Date('2026-06-15T21:59:00Z');
      expect(isOverdue()).toBe(false);
      now = new Date('2026-06-15T22:00:00Z');
      expect(isOverdue()).toBe(true);
      expect(list('overdue=true').items.map((one) => one.id)).toContain(order.id);

      order.status = 'completed';
      expect(isOverdue()).toBe(false);
    });

    it('names every wrong value of the address', () => {
      const answer = send(
        'GET',
        '/work-orders?status=open&priority=big&createdFrom=1999-12-31&dueFrom=1999-12-31' +
          '&dueTo=2101-01-01&sort=title&page=0&pageSize=101',
      );

      expect(answer).toEqual({
        status: 400,
        body: {
          status: 400,
          code: 'request.invalid',
          errors: {
            status: ['This value is not one of the choices.'],
            priority: ['This value is not one of the choices.'],
            createdFrom: ['Use a date from 2000 to 2100.'],
            dueFrom: ['Use a date from 2000 to 2100.'],
            dueTo: ['Use a date from 2000 to 2100.'],
            sort: ['This value is not one of the choices.'],
            page: ['Use a number from 1 to 10000.'],
            pageSize: ['Use a number from 1 to 100.'],
          },
        },
      });
    });
  });

  describe('changing an order', () => {
    it('creates an order with the next number', () => {
      const { status, body } = send('POST', '/work-orders', newOrder());

      expect(status).toBe(201);
      expect(body).toMatchObject({
        number: 'WO-000301',
        title: 'Oven stays cold',
        description: null,
        status: 'new',
        version: 1,
        createdByName: 'Maria Keller',
        history: [{ action: 'create', fromStatus: null, toStatus: 'new' }],
      });
      expect(list().items[0].number).toBe('WO-000301');
    });

    it('gives the field messages of the API', () => {
      const { status, body } = send('POST', '/work-orders', {
        customerId: '',
        title: 'ab',
        description: 'x'.repeat(2001),
        priority: null,
        dueDate: '2101-01-01',
      });

      expect(status).toBe(400);
      expect(body).toMatchObject({
        errors: {
          customerId: ['This field is required.'],
          title: ['Use 3 to 120 characters.'],
          description: ['Use up to 2000 characters.'],
          appliance: ['This field is required.'],
          priority: ['This field is required.'],
          dueDate: ['Use a date from 2000 to 2100.'],
        },
      });
    });

    it('refuses an unknown and an archived customer', () => {
      const archived = data.customers.find((customer) => customer.isArchived)!;

      expect(
        send('POST', '/work-orders', { ...newOrder(), customerId: NOBODY }).body,
      ).toMatchObject({ errors: { customerId: ["This customer doesn't exist."] } });
      expect(
        send('POST', '/work-orders', { ...newOrder(), customerId: archived.id }),
      ).toMatchObject({ status: 409, body: { code: 'work_order.customer_archived' } });
    });

    it('refuses a version that is no longer the current one', () => {
      const { id, version } = orderIn('assigned');
      const body = { action: 'start', version };

      expect(send('POST', `/work-orders/${id}/status`, body).status).toBe(200);
      expect(send('POST', `/work-orders/${id}/status`, body)).toMatchObject({
        status: 409,
        body: {
          code: 'work_order.stale_version',
          detail: 'Someone else changed this order. Reload it and try again.',
        },
      });
    });

    it('raises the version only when something changed', () => {
      const order = orderIn('assigned');
      const { id, version } = order;
      const same = {
        customerId: order.customerId,
        title: order.title,
        description: order.description,
        appliance: order.appliance,
        priority: order.priority,
        dueDate: order.dueDate,
        version,
      };

      expect(send('PUT', `/work-orders/${id}`, same).body).toMatchObject({ version });
      expect(send('PUT', `/work-orders/${id}`, { ...same, title: 'New title' }).body).toMatchObject(
        { version: version + 1, title: 'New title' },
      );
    });

    it('assigns only to an active technician', () => {
      const { id, version } = orderIn('new');
      const assign = (technicianId: string) =>
        send('PUT', `/work-orders/${id}/assignee`, { technicianId, version });

      expect(assign(NOBODY).body).toMatchObject({
        errors: { technicianId: ["This user doesn't exist."] },
      });
      expect(assign(idOf('user', 1)).body).toMatchObject({
        code: 'work_order.technician_not_available',
      });

      const { body } = assign(JONAS);
      expect(body).toMatchObject({
        status: 'assigned',
        technician: { displayName: 'Jonas Weber' },
      });
      expect((body as WorkOrder).history.at(-1)).toMatchObject({
        action: 'assign',
        fromStatus: 'new',
        toStatus: 'assigned',
        toTechnicianName: 'Jonas Weber',
      });

      enter(TECHNICIAN);
      expect(send('GET', `/work-orders/${id}`).status).toBe(200);
    });

    it.each(table.commentRequired)('asks for a comment to %s', (action) => {
      const { id, version } = orderIn(action === 'reopen' ? 'completed' : 'inProgress');

      expect(
        send('POST', `/work-orders/${id}/status`, { action, comment: ' ', version }),
      ).toMatchObject({ status: 409, body: { code: 'work_order.comment_required' } });
    });

    it('completes only with a labour line, and keeps the last one', () => {
      const order = orderIn('inProgress');
      order.lines = [];
      const path = `/work-orders/${order.id}`;
      const complete = () =>
        send('POST', `${path}/status`, { action: 'complete', version: order.version });

      expect(complete().body).toMatchObject({ code: 'work_order.labour_required' });
      send('POST', `${path}/lines`, {
        kind: 'labour',
        description: 'Repair',
        quantity: 1,
        unitPrice: 60,
        version: order.version,
      });
      expect(complete().body).toMatchObject({
        status: 'completed',
        completedAt: now.toISOString(),
      });
      expect(
        send('DELETE', `${path}/lines/${order.lines[0].id}?version=${order.version}`).body,
      ).toMatchObject({ code: 'work_order.labour_required' });
    });

    it('rounds each line half up and then adds the lines', () => {
      const order = orderIn('inProgress');
      order.lines = [];
      const add = (kind: string, quantity: number, unitPrice: number) =>
        send('POST', `/work-orders/${order.id}/lines`, {
          kind,
          description: 'Line',
          quantity,
          unitPrice,
          version: order.version,
        });

      add('labour', 1.15, 0.7);
      add('part', 0.05, 0.1);

      // 0.805 and 0.005 are both halves of a cent.
      expect(add('part', 1.01, 0.5).body).toMatchObject({
        lines: [{ total: 0.81 }, { total: 0.01 }, { total: 0.51 }],
        labourTotal: 0.81,
        partsTotal: 0.52,
        total: 1.33,
      });
    });

    it('checks the numbers of a line', () => {
      const { id, version } = orderIn('inProgress');

      expect(
        send('POST', `/work-orders/${id}/lines`, {
          kind: 'part',
          description: 'P',
          quantity: 0,
          unitPrice: 1.005,
          version,
        }).body,
      ).toMatchObject({
        errors: {
          description: ['Use 2 to 200 characters.'],
          quantity: ['Use a number above 0, up to 1000.'],
          unitPrice: ['Use at most 2 decimals.'],
        },
      });
    });

    it('changes and removes a line, and does not find one of another order', () => {
      const order = orderIn('inProgress');
      order.lines = [];
      const path = `/work-orders/${order.id}/lines`;
      const line = { description: 'Pump', quantity: 2, unitPrice: 10 };
      send('POST', path, { ...line, kind: 'part', version: order.version });
      const [{ id }] = order.lines;

      expect(
        send('PUT', `${path}/${id}`, { ...line, quantity: 3, version: order.version }).body,
      ).toMatchObject({ total: 30 });
      expect(send('DELETE', `${path}/${NOBODY}?version=${order.version}`)).toMatchObject({
        status: 404,
        body: { code: 'work_order.line_not_found' },
      });
      expect(send('DELETE', `${path}/${id}?version=${order.version}`).body).toMatchObject({
        lines: [],
        total: 0,
      });
    });

    it('adds a note without a new version', () => {
      const { id, version } = orderIn('assigned');

      expect(send('POST', `/work-orders/${id}/notes`, { text: '' }).status).toBe(400);
      const { body } = send('POST', `/work-orders/${id}/notes`, { text: ' Called. ' });

      expect(body).toMatchObject({ version });
      expect((body as WorkOrder).notes.at(-1)).toMatchObject({
        text: 'Called.',
        authorName: 'Maria Keller',
      });
    });

    it('hands out copies, so a page can not change the data', () => {
      const { id } = orderIn('assigned');

      get<WorkOrder>(`/work-orders/${id}`).customer.name = 'Changed';

      expect(get<WorkOrder>(`/work-orders/${id}`).customer.name).not.toBe('Changed');
    });
  });

  describe('customers', () => {
    it('lists them by name and leaves the archived ones out until asked', () => {
      const archived = data.customers.filter((customer) => customer.isArchived).length;
      const shown = get<Paged<Customer>>('/customers?pageSize=100');
      const all = get<Paged<Customer>>('/customers?pageSize=100&includeArchived=true');

      expect(archived).toBeGreaterThan(0);
      expect(all.total).toBe(40);
      expect(shown.total).toBe(40 - archived);
      const names = shown.items.map((customer) => customer.name);
      expect(names).toEqual([...names].sort((a, b) => a.localeCompare(b, 'en')));
    });

    it('creates, changes and archives a customer', () => {
      const values = { name: ' Cafe Nord ', phone: '030 555 01 01', email: '', address: null };
      const created = send('POST', '/customers', values);
      const customer = created.body as Customer;

      expect(created.status).toBe(201);
      expect(customer).toMatchObject({ name: 'Cafe Nord', email: null, isArchived: false });

      expect(
        send('PUT', `/customers/${customer.id}`, { ...values, name: 'Cafe Sued' }).body,
      ).toMatchObject({ name: 'Cafe Sued' });
      send('POST', `/customers/${customer.id}/archive`);

      expect(get<Paged<Customer>>('/customers?search=cafe%20sued').total).toBe(0);
      expect(get<Paged<Customer>>('/customers?search=cafe%20sued&includeArchived=true').total).toBe(
        1,
      );
    });

    it('gives the field messages of the API', () => {
      expect(
        send('POST', '/customers', { name: 'A', phone: '', email: 'nobody' }).body,
      ).toMatchObject({
        errors: {
          name: ['Use 2 to 120 characters.'],
          phone: ['This field is required.'],
          email: ['Enter a valid email address.'],
        },
      });
      expect(send('GET', `/customers/${NOBODY}`).status).toBe(404);
    });

    it.each([
      ['a@b.de', 200],
      ['a.b+c@d-e.de', 200],
      ['mü@b.de', 200],
      ['a@b@c.de', 400],
      ['A <a@b.de>', 400],
      ['.a@b.de', 400],
      ['a..b@c.de', 400],
      ['a@.b.de', 400],
      ['a@b..de', 400],
    ])('takes the same emails as the API, %s', (email, status) => {
      const values = { name: 'Cafe Nord', phone: '030 555 01 01', email };

      expect(send('PUT', `/customers/${data.customers[0].id}`, values).status).toBe(status);
    });
  });

  describe('dashboard and report', () => {
    it('counts what the linked lists show', () => {
      const numbers = get<DashboardNumbers>('/dashboard');

      for (const { status, count } of numbers.open) {
        expect(count, status).toBe(list(`status=${status}`).total);
      }
      expect(numbers.overdue).toBe(list('overdue=true').total);
      expect(numbers).toMatchObject({ monthStart: '2026-06-01', monthEnd: '2026-06-30' });
      expect(numbers.completedThisMonth).toBe(
        list('completedFrom=2026-06-01&completedTo=2026-06-30').total,
      );
      expect(numbers.completedThisMonth).toBeGreaterThan(0);
    });

    it('starts the month at midnight at the company', () => {
      now = new Date('2026-06-30T21:59:00Z');
      expect(get<DashboardNumbers>('/dashboard').monthStart).toBe('2026-06-01');
      now = new Date('2026-06-30T22:00:00Z');
      expect(get<DashboardNumbers>('/dashboard').monthStart).toBe('2026-07-01');
      expect(get<MonthlyReport>('/reports/monthly')).toMatchObject({ year: 2026, month: 7 });
    });

    it('reports hours, late orders and totals of each technician', () => {
      data.orders = [];
      const order = sampleData(now).orders.find((one) => one.status === 'closed')!;
      data.orders.push(
        {
          ...order,
          technicianId: JONAS,
          createdAt: new Date('2026-05-10T08:00:00Z'),
          completedAt: new Date('2026-05-11T22:30:00Z'),
          dueDate: '2026-05-11',
          lines: [
            { id: 'a', kind: 'labour', description: 'Repair', quantity: 1.5, unitPrice: 60 },
            { id: 'b', kind: 'part', description: 'Pump', quantity: 1, unitPrice: 19.99 },
          ],
        },
        {
          ...order,
          technicianId: JONAS,
          createdAt: new Date('2026-05-10T08:00:00Z'),
          completedAt: new Date('2026-05-10T09:00:00Z'),
          dueDate: null,
          lines: [],
        },
      );

      const { rows } = get<MonthlyReport>('/reports/monthly?year=2026&month=5');

      expect(rows.find((row) => row.technicianId === JONAS)).toEqual({
        technicianId: JONAS,
        technicianName: 'Jonas Weber',
        completed: 2,
        averageHours: 19.8,
        late: 1,
        labourTotal: 90,
        partsTotal: 19.99,
      });
      expect(rows.filter((row) => row.completed === 0).every((row) => !row.averageHours)).toBe(
        true,
      );
    });

    it('needs the year and the month together', () => {
      expect(send('GET', '/reports/monthly?year=2026')).toMatchObject({
        status: 400,
        body: { errors: { month: ['This field is required.'] } },
      });
      expect(send('GET', '/reports/monthly?year=2026&month=13')).toMatchObject({
        body: { errors: { month: ['Use a number from 1 to 12.'] } },
      });
    });
  });

  // The days around the changes of the clock, a leap day and the turn of a year.
  describe.each(['2027-03-28', '2028-02-29', '2026-10-25', '2027-01-01', '2030-07-09'])(
    'on %s',
    (today) => {
      it.each(['00:30', '12:00', '23:30'])('has work for today and nothing later, %s', (time) => {
        start(`${today}T${time}:00+01:00`);
        enter(MANAGER);
        const moments = data.orders.flatMap((order) => [
          order.createdAt,
          order.completedAt ?? order.createdAt,
          ...order.notes.map((note) => note.createdAt),
          ...order.history.map((entry) => entry.changedAt),
        ]);
        const newest = Math.max(...moments.map((moment) => moment.getTime()));

        expect(newest).toBeLessThanOrEqual(now.getTime());
        expect(now.getTime() - newest).toBeLessThan(3 * 24 * 60 * 60 * 1000);
        const numbers = get<DashboardNumbers>('/dashboard');
        expect(numbers.overdue).toBeGreaterThan(0);
        expect(numbers.open.every(({ count }) => count > 0)).toBe(true);
      });
    },
  );
});
