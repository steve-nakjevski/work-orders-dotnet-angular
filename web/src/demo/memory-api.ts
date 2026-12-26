import { HttpParams } from '@angular/common/http';
import { Paged } from '../app/core/paged.model';
import { CurrentUser, Role } from '../app/core/user.model';
import { Customer, CustomerValues } from '../app/customers/customer.model';
import { DashboardNumbers } from '../app/dashboard/dashboard.model';
import { MonthlyReport, MonthlyReportRow } from '../app/reports/report.model';
import { DIRECTIONS, SORTS } from '../app/work-orders/list-filters';
import {
  LineKind,
  LineValues,
  OrderValues,
  PRIORITIES,
  STATUSES,
  StatusAction,
} from '../app/work-orders/work-order.model';
import { Checks, trimToNull } from './checks';
import { addDays, dayOf, firstDayOfMonth, startOf, startOfWeek } from './company-time';
import { OrderQuery, Orders, noQuery, totalOf } from './orders';
import {
  Problem,
  forbidden,
  invalid,
  noSuchAddress,
  notFound,
  notLoggedIn,
  wrongLogin,
} from './problem';
import { Data, IdKind, Order, User, idOf } from './sample-data';
import { isOpen } from './status-rules';

const TEXT_MAX = 2000;
const YEAR_MIN = 2000;
const YEAR_MAX = 2100;
const WEEKS = 8;
const NEEDS_ATTENTION_ROWS = 5;
const NEEDS_ATTENTION_DAYS = 7;

const OPEN_STATUSES = STATUSES.filter(isOpen);

const LINE_KINDS: readonly LineKind[] = ['labour', 'part'];
const STATUS_ACTIONS: readonly StatusAction[] = [
  'start',
  'waitForParts',
  'resume',
  'complete',
  'reopen',
  'close',
  'cancel',
];

/** The API trusts nothing in a body, so every field may be missing. */
type Body<T> = Partial<{ [K in keyof T]: T[K] | null }>;

interface Request {
  user: CurrentUser;
  /** The ids in the address, in their order. */
  ids: string[];
  query: HttpParams;
  body: unknown;
}

interface Route {
  method: string;
  path: RegExp;
  role?: Role;
  /** 200 without this. */
  status?: number;
  handle: (request: Request) => unknown;
}

export interface Answer {
  status: number;
  body: unknown;
}

/** Who is logged in. The browser keeps it, so a reload of the page stays logged in. */
export interface Login {
  userId: string | null;
}

/**
 * The endpoints of the API, answered from memory. The checks run in the order of the API:
 * login, role, the fields of the request, not found, the version, the rule.
 */
export class MemoryApi {
  private readonly orders: Orders;
  private readonly routes: Route[];
  private lastId = 1_000_000;

  constructor(
    private readonly data: Data,
    private readonly login: Login,
    private readonly now: () => Date,
  ) {
    this.orders = new Orders(data, now, (kind) => this.newId(kind));
    this.routes = [
      route('GET', '/auth/me', ({ user }) => user),
      route('GET', '/dashboard', ({ user }) => this.dashboard(user)),
      route('GET', '/technicians', () => this.technicians(), { role: 'manager' }),

      route('GET', '/customers', ({ query }) => this.customers(query), { role: 'manager' }),
      route('POST', '/customers', ({ body }) => this.createCustomer(body as Body<CustomerValues>), {
        role: 'manager',
        status: 201,
      }),
      route('GET', '/customers/:id', ({ ids }) => this.customer(ids[0]), { role: 'manager' }),
      route(
        'PUT',
        '/customers/:id',
        ({ ids, body }) => this.updateCustomer(ids[0], body as Body<CustomerValues>),
        { role: 'manager' },
      ),
      route(
        'POST',
        '/customers/:id/archive',
        ({ ids }) => Object.assign(this.customer(ids[0]), { isArchived: true }),
        { role: 'manager' },
      ),

      route('GET', '/work-orders', ({ query, user }) => this.list(query, user)),
      route('POST', '/work-orders', (request) => this.createOrder(request), {
        role: 'manager',
        status: 201,
      }),
      route('GET', '/work-orders/:id', ({ ids, user }) =>
        this.orders.toResponse(this.orders.find(ids[0], user), user),
      ),
      route('PUT', '/work-orders/:id', (request) => this.updateOrder(request)),
      route('PUT', '/work-orders/:id/assignee', (request) => this.assign(request)),
      route('POST', '/work-orders/:id/status', (request) => this.changeStatus(request)),
      route('POST', '/work-orders/:id/notes', (request) => this.addNote(request)),
      route('POST', '/work-orders/:id/lines', (request) => this.addLine(request)),
      route('PUT', '/work-orders/:id/lines/:id', (request) => this.updateLine(request)),
      route('DELETE', '/work-orders/:id/lines/:id', (request) => this.removeLine(request)),

      route('GET', '/reports/monthly', ({ query }) => this.report(query), { role: 'manager' }),
    ];
  }

  answer(method: string, path: string, query: HttpParams, body: unknown): Answer {
    try {
      return this.run(method, path, query, body);
    } catch (problem) {
      if (problem instanceof Problem) {
        return { status: problem.status, body: { ...problem.body, status: problem.status } };
      }
      throw problem;
    }
  }

  private run(method: string, path: string, query: HttpParams, body: unknown): Answer {
    // These need no login. No request leaves the page, so there is no token to hand out.
    switch (`${method} ${path}`) {
      case 'GET /api/auth/antiforgery':
        return { status: 204, body: null };
      case 'POST /api/auth/login':
        return { status: 200, body: this.logIn(body as Body<{ email: string }>) };
    }

    const user = this.data.users.find((one) => one.id === this.login.userId);
    if (!user) {
      throw notLoggedIn();
    }
    if (method === 'POST' && path === '/api/auth/logout') {
      this.login.userId = null;
      return { status: 204, body: null };
    }

    for (const { path: pattern, role, status = 200, handle, ...found } of this.routes) {
      const match = found.method === method && pattern.exec(path);
      if (match) {
        if (role && role !== user.role) {
          throw forbidden();
        }
        const answer = handle({
          user: publicUser(user),
          ids: match.slice(1),
          query,
          body: body ?? {},
        });
        // A copy, so a page never holds a piece of the data itself.
        return { status, body: structuredClone(answer) };
      }
    }
    throw noSuchAddress();
  }

  /** The demo has no passwords. The two buttons of the login page send only the email. */
  private logIn({ email }: Body<{ email: string }>): CurrentUser {
    const user = this.data.users.find((one) => one.isActive && one.email === email);
    if (!user) {
      throw wrongLogin();
    }
    this.login.userId = user.id;
    return publicUser(user);
  }

  // Work orders

  private list(params: HttpParams, user: CurrentUser) {
    const text = (name: string) => trimToNull(params.get(name));
    const query: OrderQuery = {
      status: params.getAll('status') ?? [],
      priority: text('priority'),
      technicianId: text('technicianId'),
      customerId: text('customerId'),
      overdue: params.get('overdue') === 'true',
      createdFrom: text('createdFrom'),
      createdTo: text('createdTo'),
      completedFrom: text('completedFrom'),
      completedTo: text('completedTo'),
      dueFrom: text('dueFrom'),
      dueTo: text('dueTo'),
      search: params.get('search'),
      sort: text('sort'),
      direction: text('direction'),
    };

    const checks = new Checks()
      .choice('priority', query.priority, PRIORITIES)
      .day('createdFrom', query.createdFrom)
      .day('createdTo', query.createdTo)
      .day('completedFrom', query.completedFrom)
      .day('completedTo', query.completedTo)
      .day('dueFrom', query.dueFrom)
      .day('dueTo', query.dueTo)
      .optionalText('search', query.search, 100)
      .choice('sort', query.sort, SORTS)
      .choice('direction', query.direction, DIRECTIONS);
    const page = pageOf(params, checks);
    query.status.forEach((status) => checks.choice('status', status, STATUSES));
    checks.done();

    const found = this.orders.sort(this.orders.search(query, user), query.sort, query.direction);
    return {
      ...paged(found, page, (order) => this.orders.toListItem(order)),
      today: dayOf(this.now()),
    };
  }

  private createOrder({ body, user }: Request) {
    const values = body as Body<OrderValues>;
    orderChecks(values).done();
    const { isArchived } = this.knownCustomer(values.customerId!);
    const order = this.orders.create(values as OrderValues, isArchived, user);
    return this.orders.toResponse(order, user);
  }

  private updateOrder({ ids, body, user }: Request) {
    const values = body as Body<OrderValues & { version: number }>;
    orderChecks(values).given('version', values.version).done();

    return this.change(ids[0], values.version!, user, (order) => {
      const { isArchived } = this.knownCustomer(values.customerId!);
      this.orders.update(order, values as OrderValues, isArchived, user);
    });
  }

  private assign({ ids, body, user }: Request) {
    const { technicianId, version } = body as Body<{ technicianId: string; version: number }>;
    if (technicianId === undefined) {
      // Null takes the technician off, so a body without the field is a mistake and not a wish.
      throw new Problem(400, { code: 'request.invalid' });
    }
    new Checks().given('version', version).done();

    return this.change(ids[0], version!, user, (order) => {
      if (technicianId === null) {
        this.orders.unassign(order, user);
        return;
      }
      if (!this.data.users.some((one) => one.id === technicianId)) {
        throw invalid({ technicianId: ["This user doesn't exist."] });
      }
      this.orders.assign(order, technicianId, user);
    });
  }

  private changeStatus({ ids, body, user }: Request) {
    const { action, comment, version } = body as Body<{
      action: StatusAction;
      comment: string;
      version: number;
    }>;
    new Checks()
      .given('action', action)
      .choice('action', action, STATUS_ACTIONS)
      .optionalText('comment', comment, TEXT_MAX)
      .given('version', version)
      .done();

    return this.change(ids[0], version!, user, (order) =>
      this.orders.changeStatus(order, action!, trimToNull(comment), user),
    );
  }

  private addNote({ ids, body, user }: Request) {
    const { text } = body as Body<{ text: string }>;
    new Checks().text('text', text, 1, TEXT_MAX).done();

    const order = this.orders.find(ids[0], user);
    this.orders.addNote(order, text!, user);
    return this.orders.toResponse(order, user);
  }

  private addLine({ ids, body, user }: Request) {
    const values = body as Body<LineValues & { kind: LineKind; version: number }>;
    lineChecks(
      new Checks().given('kind', values.kind).choice('kind', values.kind, LINE_KINDS),
      values,
    ).done();

    return this.change(ids[0], values.version!, user, (order) =>
      this.orders.addLine(order, values.kind!, values as LineValues, user),
    );
  }

  private updateLine({ ids, body, user }: Request) {
    const values = body as Body<LineValues & { version: number }>;
    lineChecks(new Checks(), values).done();

    return this.change(ids[0], values.version!, user, (order) =>
      this.orders.updateLine(order, ids[1], values as LineValues, user),
    );
  }

  private removeLine({ ids, query, user }: Request) {
    const version = numberIn(query, 'version');
    new Checks().given('version', version).done();

    return this.change(ids[0], version!, user, (order) =>
      this.orders.removeLine(order, ids[1], user),
    );
  }

  /** Every change of an order looks for it first, then at the version, and answers with all of it. */
  private change(id: string, version: number, user: CurrentUser, apply: (order: Order) => void) {
    const order = this.orders.findCurrent(id, version, user);
    apply(order);
    return this.orders.toResponse(order, user);
  }

  private technicians() {
    return this.data.users
      .filter((user) => user.role === 'technician' && user.isActive)
      .sort(byName((user) => user.displayName))
      .map(({ id, displayName }) => ({ id, displayName }));
  }

  // Customers

  private customers(params: HttpParams): Paged<Customer> {
    const checks = new Checks().optionalText('search', params.get('search'), 100);
    const page = pageOf(params, checks);
    checks.done();

    const text = trimToNull(params.get('search'))?.toLowerCase() ?? '';
    const withArchived = params.get('includeArchived') === 'true';
    const found = this.data.customers
      .filter((customer) => withArchived || !customer.isArchived)
      .filter((customer) => customer.name.toLowerCase().includes(text))
      .sort(byName((customer) => customer.name));
    return paged(found, page, (customer) => customer);
  }

  private customer(id: string): Customer {
    const customer = this.data.customers.find((one) => one.id === id.toLowerCase());
    if (!customer) {
      throw notFound();
    }
    return customer;
  }

  private knownCustomer(id: string): Customer {
    const customer = this.data.customers.find((one) => one.id === id);
    if (!customer) {
      throw invalid({ customerId: ["This customer doesn't exist."] });
    }
    return customer;
  }

  private createCustomer(values: Body<CustomerValues>): Customer {
    const customer = { id: '', ...checkedCustomer(values), isArchived: false };
    customer.id = this.newId('customer');
    this.data.customers.push(customer);
    return customer;
  }

  private updateCustomer(id: string, values: Body<CustomerValues>): Customer {
    const checked = checkedCustomer(values);
    return Object.assign(this.customer(id), checked);
  }

  // Dashboard and report

  /** Every number is a count of the list with the filter that the number links to, as in the API. */
  private dashboard(user: CurrentUser): DashboardNumbers {
    const today = dayOf(this.now());
    const [year, month] = today.split('-').map(Number);
    const monthStart = firstDayOfMonth(year, month);
    const monthEnd = addDays(firstDayOfMonth(year, month + 1), -1);
    const monday = startOfWeek(today);
    const sunday = addDays(monday, 6);

    const find = (query: Partial<OrderQuery>) => this.orders.search({ ...noQuery, ...query }, user);
    const count = (query: Partial<OrderQuery>) => find(query).length;
    const completed = find({ completedFrom: monthStart, completedTo: monthEnd });
    const withDueDate = completed.filter((order) => order.dueDate !== null);

    return {
      today,
      open: OPEN_STATUSES.map((status) => ({ status, count: count({ status: [status] }) })),
      overdue: count({ overdue: true }),
      dueThisWeek: {
        from: monday,
        to: sunday,
        count: count({ status: OPEN_STATUSES, dueFrom: monday, dueTo: sunday }),
        dueToday: count({ status: OPEN_STATUSES, dueFrom: today, dueTo: today }),
      },
      doneOnTime: {
        onTime: withDueDate.filter((order) => !wasLate(order)).length,
        withDueDate: withDueDate.length,
      },
      completedThisMonth: completed.length,
      monthStart,
      monthEnd,
      completedPerWeek: Array.from({ length: WEEKS }, (_, index) => {
        const from = addDays(monday, 7 * (index + 1 - WEEKS));
        const to = addDays(from, 6);
        return { from, to, count: count({ completedFrom: from, completedTo: to }) };
      }),
      openPerTechnician:
        user.role === 'manager'
          ? this.openPerTechnician((id) => count({ status: OPEN_STATUSES, technicianId: id }))
          : null,
      // The due filter leaves out the orders without a due date, as in the API.
      needsAttention: this.orders
        .sort(
          find({ status: OPEN_STATUSES, dueTo: addDays(today, NEEDS_ATTENTION_DAYS) }),
          'dueDate',
          'asc',
        )
        .slice(0, NEEDS_ATTENTION_ROWS)
        .map((order) => this.orders.toListItem(order)),
    };
  }

  /** Everyone who holds an open order, also someone who left, and the active technicians with 0. */
  private openPerTechnician(countOf: (id: string) => number) {
    const compareNames = byName((user: User) => user.displayName);
    return this.data.users
      .map((user) => ({ user, count: countOf(user.id) }))
      .filter(({ user, count }) => count > 0 || (user.role === 'technician' && user.isActive))
      .sort(
        (a, b) =>
          b.count - a.count || compareNames(a.user, b.user) || a.user.id.localeCompare(b.user.id),
      )
      .map(({ user, count }) => ({ technicianId: user.id, name: user.displayName, count }));
  }

  private report(params: HttpParams): MonthlyReport {
    const given = { year: numberIn(params, 'year'), month: numberIn(params, 'month') };
    if (given.year !== null || given.month !== null) {
      new Checks()
        .given('year', given.year)
        .given('month', given.month)
        .range('year', given.year, YEAR_MIN, YEAR_MAX)
        .range('month', given.month, 1, 12)
        .done();
    }

    const [thisYear, thisMonth] = dayOf(this.now()).split('-').map(Number);
    const year = given.year ?? thisYear;
    const month = given.month ?? thisMonth;
    const from = startOf(firstDayOfMonth(year, month));
    const to = startOf(firstDayOfMonth(year, month + 1));

    const done = this.data.orders.filter(
      (order) =>
        (order.status === 'completed' || order.status === 'closed') &&
        order.completedAt! >= from &&
        order.completedAt! < to,
    );
    const rows = this.data.users
      .map((user) => ({ user, orders: done.filter((order) => order.technicianId === user.id) }))
      .filter(
        ({ user, orders }) => (user.role === 'technician' && user.isActive) || orders.length > 0,
      )
      .sort(byName(({ user }) => user.displayName))
      .map(({ user, orders }) => reportRow(user, orders));
    return { year, month, rows };
  }

  /** Above every number in the sample data, so a new id is always free. */
  private newId(kind: IdKind): string {
    return idOf(kind, ++this.lastId);
  }
}

/** ":id" stands for an id. Any other text in its place is an address that doesn't exist. */
function route(
  method: string,
  path: string,
  handle: Route['handle'],
  options: Pick<Route, 'role' | 'status'> = {},
): Route {
  const id = '([0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12})';
  return {
    method,
    path: new RegExp(`^/api${path.replaceAll(':id', id)}$`),
    handle,
    ...options,
  };
}

function publicUser({ id, displayName, role }: User): CurrentUser {
  return { id, displayName, role };
}

function numberIn(params: HttpParams, name: string): number | null {
  const text = trimToNull(params.get(name));
  if (text !== null && !/^-?\d+$/.test(text)) {
    throw new Problem(400, { code: 'request.invalid' });
  }
  return text === null ? null : Number(text);
}

interface Page {
  page: number;
  pageSize: number;
}

function pageOf(params: HttpParams, checks: Checks): Page {
  const page = numberIn(params, 'page') ?? 1;
  const pageSize = numberIn(params, 'pageSize') ?? 25;
  checks.range('page', page, 1, 10_000).range('pageSize', pageSize, 1, 100);
  return { page, pageSize };
}

function paged<T, R>(all: T[], { page, pageSize }: Page, select: (item: T) => R): Paged<R> {
  const items = all.slice((page - 1) * pageSize, page * pageSize).map(select);
  return { items, page, pageSize, total: all.length };
}

/** The database sorts by the letters first, so "Müller" is next to "Muller". */
function byName<T>(nameOf: (item: T) => string): (a: T, b: T) => number {
  const collator = new Intl.Collator('en');
  return (a, b) => collator.compare(nameOf(a), nameOf(b));
}

function orderChecks(values: Body<OrderValues>): Checks {
  return new Checks()
    .given('customerId', values.customerId)
    .text('title', values.title, 3, 120)
    .optionalText('description', values.description, TEXT_MAX)
    .text('appliance', values.appliance, 2, 120)
    .given('priority', values.priority)
    .choice('priority', values.priority, PRIORITIES)
    .day('dueDate', values.dueDate);
}

/** A part may cost nothing, but a line without a quantity makes no sense. */
function lineChecks(checks: Checks, values: Body<LineValues & { version: number }>): Checks {
  return checks
    .text('description', values.description, 2, 200)
    .amount('quantity', values.quantity, 1000, { aboveZero: true })
    .amount('unitPrice', values.unitPrice, 100_000, { aboveZero: false })
    .given('version', values.version);
}

function checkedCustomer(values: Body<CustomerValues>): CustomerValues {
  new Checks()
    .text('name', values.name, 2, 120)
    .text('phone', values.phone, 5, 30)
    .email('email', values.email, 254)
    .optionalText('address', values.address, 300)
    .done();

  return {
    name: values.name!.trim(),
    phone: values.phone!.trim(),
    email: trimToNull(values.email),
    address: trimToNull(values.address),
  };
}

/** For a completed order. The due date still counts, up to midnight at the company. */
function wasLate(order: Order): boolean {
  return order.dueDate !== null && dayOf(order.completedAt!) > order.dueDate;
}

function reportRow(user: User, orders: Order[]): MonthlyReportRow {
  const hours = orders.map(
    (order) => (order.completedAt!.getTime() - order.createdAt.getTime()) / (60 * 60 * 1000),
  );
  const average = hours.reduce((sum, one) => sum + one, 0) / orders.length;
  // Each line is rounded on its own, so the lines of all orders can be added together.
  const lines = orders.flatMap((order) => order.lines);

  return {
    technicianId: user.id,
    technicianName: user.displayName,
    completed: orders.length,
    averageHours: orders.length > 0 ? Math.round(average * 10) / 10 : null,
    late: orders.filter(wasLate).length,
    labourTotal: totalOf(lines, 'labour'),
    partsTotal: totalOf(lines, 'part'),
  };
}
