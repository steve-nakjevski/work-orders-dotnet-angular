import { HttpParams } from '@angular/common/http';
import { Paged } from '../app/core/paged.model';
import { Customer } from '../app/customers/customer.model';
import { DashboardNumbers } from '../app/dashboard/dashboard.model';
import { MonthlyReport } from '../app/reports/report.model';
import { STATUSES, WorkOrder, WorkOrderListResult } from '../app/work-orders/work-order.model';
import table from '../../../tests/allowed-actions.json';
import { addDays } from './company-time';
import { Answer, MemoryApi } from './memory-api';
import { Data, Order, User, idOf, sampleData } from './sample-data';

const MANAGER = 'manager@example.com';
const TECHNICIAN = 'technician@example.com';
const JONAS = idOf('user', 3);
const OTHER_TECHNICIAN = idOf('user', 4);
const NOBODY = '99999999-0000-4000-8000-000000000000';

const OPEN_ORDERS = 'status=new&status=assigned&status=inProgress&status=waitingForParts';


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
  const list = (query = '') => get<WorkOrderListResult>(`/work-orders?pageSize=100&${query}`);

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
      const first = get<WorkOrderListResult>('/work-orders');
      const second = get<WorkOrderListResult>('/work-orders?page=2');

      expect(first).toMatchObject({ page: 1, pageSize: 25, total: 300 });
      expect(first.items[0].number).toBe('WO-000300');
      expect(first.items).toHaveLength(25);
      expect(second.items[0].number).toBe('WO-000275');
      expect(get<WorkOrderListResult>('/work-orders?page=99').items).toEqual([]);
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

    it('calls an open order due soon on its due date and the day before', () => {
      const order = orderIn('inProgress');
      order.dueDate = '2026-06-17';
      const isDueSoon = () => list().items.find((one) => one.id === order.id)!.isDueSoon;

      now = new Date('2026-06-15T21:59:00Z');
      expect(isDueSoon()).toBe(false);
      now = new Date('2026-06-15T22:00:00Z');
      expect(isDueSoon()).toBe(true);
      now = new Date('2026-06-17T21:59:00Z');
      expect(isDueSoon()).toBe(true);
      now = new Date('2026-06-17T22:00:00Z');
      expect(isDueSoon()).toBe(false);

      now = new Date('2026-06-17T10:00:00Z');
      order.status = 'completed';
      expect(isDueSoon()).toBe(false);
    });

    it('says which day it is at the company', () => {
      now = new Date('2026-06-15T21:59:00Z');
      expect(list().today).toBe('2026-06-15');
      now = new Date('2026-06-15T22:00:00Z');
      expect(list().today).toBe('2026-06-16');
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
    const dashboard = () => get<DashboardNumbers>('/dashboard');
    const weeksOf = ({ completedPerWeek }: DashboardNumbers) =>
      completedPerWeek.map(({ from, to, count }) => `${from} to ${to}: ${count}`);
    const barsOf = ({ openPerTechnician }: DashboardNumbers) =>
      openPerTechnician!.map(({ name, count }) => `${name}: ${count}`);
    const numbersOf = ({ needsAttention }: DashboardNumbers) =>
      needsAttention.map((order) => order.number);

    /** Only these orders, so a test knows every count. They get the numbers 1, 2, 3 and so on. */
    function haveOnly(...orders: Partial<Order>[]): void {
      const [sample] = data.orders;
      data.orders = orders.map((order, index) => ({
        ...sample,
        id: idOf('order', index + 1),
        number: index + 1,
        status: 'assigned',
        technicianId: JONAS,
        dueDate: null,
        createdAt: new Date('2026-01-05T08:00:00Z'),
        completedAt: null,
        ...order,
      }));
    }

    const completedAt = (moment: string, order: Partial<Order> = {}): Partial<Order> => ({
      status: 'completed',
      completedAt: new Date(moment),
      ...order,
    });

    it.each([MANAGER, TECHNICIAN])('counts what the linked lists show, for %s', (email) => {
      enter(email);
      const total = (filter: string) => list(filter).total;

      const numbers = dashboard();
      const { today, dueThisWeek: week } = numbers;

      expect(numbers.open.map(({ status }) => status)).toEqual([
        'new',
        'assigned',
        'inProgress',
        'waitingForParts',
      ]);
      for (const { status, count } of numbers.open) {
        expect(count, status).toBe(total(`status=${status}`));
      }
      expect(numbers.open.reduce((sum, { count }) => sum + count, 0)).toBe(total(OPEN_ORDERS));
      expect(numbers.overdue).toBe(total('overdue=true'));
      expect(week.count).toBe(total(`${OPEN_ORDERS}&dueFrom=${week.from}&dueTo=${week.to}`));
      expect(week.dueToday).toBe(total(`${OPEN_ORDERS}&dueFrom=${today}&dueTo=${today}`));
      expect(numbers).toMatchObject({ monthStart: '2026-06-01', monthEnd: '2026-06-30' });
      expect(numbers.completedThisMonth).toBe(
        total('completedFrom=2026-06-01&completedTo=2026-06-30'),
      );
      expect(numbers.completedPerWeek).toHaveLength(8);
      for (const { from, to, count } of numbers.completedPerWeek) {
        expect(count, from).toBe(total(`completedFrom=${from}&completedTo=${to}`));
      }
      for (const { technicianId, name, count } of numbers.openPerTechnician ?? []) {
        expect(count, name).toBe(total(`${OPEN_ORDERS}&technicianId=${technicianId}`));
      }
    });

    describe('at 00:30 on Wednesday 1 April', () => {
      beforeEach(() => {
        start('2026-03-31T22:30:00Z');
        const other = { technicianId: OTHER_TECHNICIAN };
        haveOnly(
          { status: 'new', technicianId: null, dueDate: '2026-04-01' },
          { status: 'assigned', dueDate: '2026-04-05' },
          { status: 'inProgress', dueDate: '2026-03-31' },
          { status: 'waitingForParts', dueDate: '2026-03-29', ...other },
          { status: 'assigned', ...other },
          { status: 'cancelled', dueDate: '2026-03-31' },

          // 00:10 on 1 April. The first one is late, and its UTC day would call it on time.
          completedAt('2026-03-31T22:10:00Z', { dueDate: '2026-03-31' }),
          completedAt('2026-03-31T22:10:00Z', { dueDate: '2026-04-01' }),
          completedAt('2026-03-31T22:10:00Z', { status: 'closed', ...other }),

          // 23:50 on 31 March: this week, but not this month.
          completedAt('2026-03-31T21:50:00Z', { dueDate: '2026-03-31', ...other }),

          // Both ends of the week with the clock change, from Monday 23 to Sunday 29 March.
          completedAt('2026-03-22T22:30:00Z'),
          completedAt('2026-03-22T23:30:00Z'),
          completedAt('2026-03-29T21:30:00Z', other),
          completedAt('2026-03-29T22:30:00Z'),

          // The first hour of the eight weeks, and the hour before it.
          completedAt('2026-02-08T23:30:00Z'),
          completedAt('2026-02-08T22:30:00Z'),
        );
      });

      it('gives a manager the numbers of all orders', () => {
        enter(MANAGER);

        const numbers = dashboard();

        expect(numbers).toMatchObject({
          today: '2026-04-01',
          open: [
            { status: 'new', count: 1 },
            { status: 'assigned', count: 2 },
            { status: 'inProgress', count: 1 },
            { status: 'waitingForParts', count: 1 },
          ],
          overdue: 2,
          dueThisWeek: { from: '2026-03-30', to: '2026-04-05', count: 3, dueToday: 1 },
          doneOnTime: { onTime: 1, withDueDate: 2 },
          completedThisMonth: 3,
        });
        expect(weeksOf(numbers)).toEqual([
          '2026-02-09 to 2026-02-15: 1',
          '2026-02-16 to 2026-02-22: 0',
          '2026-02-23 to 2026-03-01: 0',
          '2026-03-02 to 2026-03-08: 0',
          '2026-03-09 to 2026-03-15: 0',
          '2026-03-16 to 2026-03-22: 1',
          '2026-03-23 to 2026-03-29: 2',
          '2026-03-30 to 2026-04-05: 5',
        ]);
        expect(barsOf(numbers)).toEqual([
          'Jonas Weber: 2',
          'Lena Hoffmann: 2',
          'Marko Ilic: 0',
          'Sofia Lindqvist: 0',
          'Tomas Novak: 0',
        ]);
        expect(numbersOf(numbers)).toEqual(['WO-000004', 'WO-000003', 'WO-000001', 'WO-000002']);
      });

      it('gives a technician only the numbers of their own orders', () => {
        enter(TECHNICIAN);

        const numbers = dashboard();

        expect(numbers).toMatchObject({
          open: [
            { status: 'new', count: 0 },
            { status: 'assigned', count: 1 },
            { status: 'inProgress', count: 1 },
            { status: 'waitingForParts', count: 0 },
          ],
          overdue: 1,
          dueThisWeek: { count: 2, dueToday: 0 },
          doneOnTime: { onTime: 1, withDueDate: 2 },
          completedThisMonth: 2,
          openPerTechnician: null,
        });
        expect(numbers.completedPerWeek.map(({ count }) => count)).toEqual([
          1, 0, 0, 0, 0, 1, 1, 3,
        ]);
        expect(numbersOf(numbers)).toEqual(['WO-000003', 'WO-000002']);
      });

      it('counts as late what the monthly report counts as late', () => {
        enter(MANAGER);
        const { onTime, withDueDate } = dashboard().doneOnTime;

        const { rows } = get<MonthlyReport>('/reports/monthly?year=2026&month=4');

        expect(withDueDate - onTime).toBe(rows.reduce((sum, row) => sum + row.late, 0));
      });
    });

    // The second night changes the clock. In the third one it is still Sunday in UTC and in New York.
    it.each([
      ['2026-04-05T21:30:00Z', '2026-04-05', '2026-03-30', '2026-04-05', 2, 1, [0, 2]],
      ['2026-04-05T22:30:00Z', '2026-04-05', '2026-04-06', '2026-04-12', 1, 2, [1, 1]],
      ['2026-03-29T21:30:00Z', '2026-03-29', '2026-03-23', '2026-03-29', 2, 1, [0, 2]],
      ['2026-03-29T22:30:00Z', '2026-03-29', '2026-03-30', '2026-04-05', 1, 2, [1, 1]],
      ['2026-12-13T22:30:00Z', '2026-12-13', '2026-12-07', '2026-12-13', 2, 1, [0, 2]],
      ['2026-12-13T23:30:00Z', '2026-12-13', '2026-12-14', '2026-12-20', 1, 2, [1, 1]],
    ])(
      'starts the week at midnight after Sunday, at %s',
      (moment, sunday, from, to, count, overdue, lastWeeks) => {
        start(moment);
        enter(MANAGER);
        const minutesAgo = (minutes: number) =>
          new Date(now.getTime() - minutes * 60_000).toISOString();
        haveOnly(
          { dueDate: addDays(sunday, -1) },
          { dueDate: sunday },
          { dueDate: addDays(sunday, 1) },
          completedAt(minutesAgo(45)),
          completedAt(minutesAgo(15)),
        );

        const numbers = dashboard();

        expect(numbers.today).toBe(to === sunday ? sunday : addDays(sunday, 1));
        expect(numbers.dueThisWeek).toEqual({ from, to, count, dueToday: 1 });
        expect(numbers.overdue).toBe(overdue);
        expect(numbers.completedPerWeek.at(-1)).toMatchObject({ from, to });
        expect(numbers.completedPerWeek.slice(-2).map((week) => week.count)).toEqual(lastWeeks);
      },
    );

    it('has a week of the old year and the month of January at New Year', () => {
      start('2026-12-31T23:30:00Z');
      enter(MANAGER);
      haveOnly(
        { dueDate: '2026-12-31' },
        { dueDate: '2027-01-03' },
        { dueDate: '2027-01-04' },
        // 23:45 on 31 December, and 00:15 on 1 January, which is one day late.
        completedAt('2026-12-31T22:45:00Z'),
        completedAt('2026-12-31T23:15:00Z', { dueDate: '2026-12-31' }),
      );

      const numbers = dashboard();

      expect(numbers).toMatchObject({
        today: '2027-01-01',
        overdue: 1,
        dueThisWeek: { from: '2026-12-28', to: '2027-01-03', count: 2, dueToday: 0 },
        doneOnTime: { onTime: 0, withDueDate: 1 },
        completedThisMonth: 1,
        monthStart: '2027-01-01',
        monthEnd: '2027-01-31',
      });
      expect(weeksOf(numbers).at(0)).toBe('2026-11-09 to 2026-11-15: 0');
      expect(weeksOf(numbers).at(-1)).toBe('2026-12-28 to 2027-01-03: 2');
    });

    it('has a 0 for every number of a company without orders', () => {
      data.orders = [];

      const numbers = dashboard();

      expect(numbers.open.map(({ count }) => count)).toEqual([0, 0, 0, 0]);
      expect(numbers).toMatchObject({
        overdue: 0,
        dueThisWeek: { from: '2026-06-15', to: '2026-06-21', count: 0, dueToday: 0 },
        doneOnTime: { onTime: 0, withDueDate: 0 },
        completedThisMonth: 0,
        needsAttention: [],
      });
      expect(numbers.completedPerWeek.map(({ count }) => count)).toEqual([0, 0, 0, 0, 0, 0, 0, 0]);
      expect(barsOf(numbers)).toEqual([
        'Jonas Weber: 0',
        'Lena Hoffmann: 0',
        'Marko Ilic: 0',
        'Sofia Lindqvist: 0',
        'Tomas Novak: 0',
      ]);
    });

    it('has a bar for everyone who holds an open order, so the bars and New add up to Open', () => {
      const [marko, sofia, tomas] = [5, 6, 7].map((id) => idOf('user', id));
      const change = (id: string, changes: Partial<User>) =>
        Object.assign(
          data.users.find((user) => user.id === id)!,
          changes,
        );
      change(marko, { isActive: false });
      change(sofia, { role: 'manager' });
      change(tomas, { isActive: false });
      haveOnly(
        { status: 'new', technicianId: null },
        { technicianId: marko },
        { technicianId: sofia },
        { technicianId: sofia },
        completedAt('2026-06-10T08:00:00Z', { technicianId: tomas }),
      );

      const numbers = dashboard();

      expect(barsOf(numbers)).toEqual([
        'Sofia Lindqvist: 2',
        'Marko Ilic: 1',
        'Jonas Weber: 0',
        'Lena Hoffmann: 0',
      ]);
      expect(numbers.open.reduce((sum, { count }) => sum + count, 0)).toBe(4);
    });

    it('sorts technicians with the same count by name, then by id', () => {
      data.users.reverse();
      for (const user of data.users) {
        user.displayName = user.id === JONAS ? 'Zoe Winter' : 'Lena Hoffmann';
      }
      data.orders = [];

      expect(dashboard().openPerTechnician!.map(({ technicianId }) => technicianId)).toEqual(
        [4, 5, 6, 7, 3].map((id) => idOf('user', id)),
      );
    });

    it('shows the first five open orders that are due in seven days or earlier', () => {
      haveOnly(
        { dueDate: '2026-06-20' },
        { dueDate: null },
        { dueDate: '2026-06-18' },
        { dueDate: '2026-06-01' },
        completedAt('2026-06-02T08:00:00Z', { dueDate: '2026-06-01' }),
        { dueDate: '2026-06-18' },
        { dueDate: '2026-07-01' },
        { dueDate: '2026-06-19' },
      );

      const numbers = dashboard();

      expect(numbersOf(numbers)).toEqual([
        'WO-000004',
        'WO-000003',
        'WO-000006',
        'WO-000008',
        'WO-000001',
      ]);
      expect(numbers.needsAttention).toEqual(
        list(`${OPEN_ORDERS}&dueTo=2026-06-22&sort=dueDate&direction=asc`).items.slice(0, 5),
      );
    });

    it('leaves out an order that is due in more than seven days', () => {
      haveOnly({ dueDate: '2026-06-23' }, { dueDate: '2026-06-22' }, { dueDate: '2026-05-01' });

      expect(numbersOf(dashboard())).toEqual(['WO-000003', 'WO-000002']);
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

  // One week from Monday to Sunday that starts a month, and a month that starts on a Friday.
  it.each([
    '2026-06-01',
    '2026-06-02',
    '2026-06-03',
    '2026-06-04',
    '2026-06-05',
    '2026-06-06',
    '2026-06-07',
    '2027-01-01',
    '2027-01-02',
    '2027-01-03',
  ])('has a dashboard that looks like a working company on %s', (today) => {
    start(`${today}T08:30:00+02:00`);
    enter(MANAGER);

    const { completedPerWeek, open, overdue } = get<DashboardNumbers>('/dashboard');
    const finishedWeeks = completedPerWeek.slice(0, -1).map(({ count }) => count);
    const allOpen = open.reduce((sum, { count }) => sum + count, 0);

    expect(Math.min(...finishedWeeks), 'the emptiest week before this one').toBeGreaterThan(0);
    expect(finishedWeeks.at(-1), 'the week before this one').toBeGreaterThan(1);
    expect(overdue / allOpen, 'the overdue part').toBeGreaterThan(0.15);
    expect(overdue / allOpen, 'the overdue part').toBeLessThan(0.35);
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
