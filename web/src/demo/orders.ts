import { CurrentUser } from '../app/core/user.model';
import {
  LineKind,
  LineValues,
  OrderValues,
  PRIORITIES,
  StatusAction,
  WorkOrder,
  WorkOrderListItem,
} from '../app/work-orders/work-order.model';
import { addDays, dayOf, startOf } from './company-time';
import { trimToNull } from './checks';
import { notFound, orderProblem } from './problem';
import { Data, IdKind, Line, Order, idOf } from './sample-data';
import { Action, allowedActions, isOpen, permit } from './status-rules';

export interface OrderQuery {
  status: string[];
  priority: string | null;
  technicianId: string | null;
  customerId: string | null;
  overdue: boolean;
  createdFrom: string | null;
  createdTo: string | null;
  completedFrom: string | null;
  completedTo: string | null;
  dueFrom: string | null;
  dueTo: string | null;
  search: string | null;
  sort: string | null;
  direction: string | null;
}

export const noQuery: OrderQuery = {
  status: [],
  priority: null,
  technicianId: null,
  customerId: null,
  overdue: false,
  createdFrom: null,
  createdTo: null,
  completedFrom: null,
  completedTo: null,
  dueFrom: null,
  dueTo: null,
  search: null,
  sort: null,
  direction: null,
};

/** Rounds each line to cents, half up. It works in whole numbers, so 1.15 x 0.7 is exact. */
function centsOf(line: Line): number {
  const product = Math.round(line.quantity * 100) * Math.round(line.unitPrice * 100);
  return Math.floor((product + 50) / 100);
}

export function totalOf(lines: Line[], kind?: LineKind): number {
  const counted = lines.filter((line) => !kind || line.kind === kind);
  return counted.reduce((sum, line) => sum + centsOf(line), 0) / 100;
}

/** The work orders in memory. Every method answers as the matching handler of the API does. */
export class Orders {
  constructor(
    private readonly data: Data,
    private readonly now: () => Date,
    private readonly newId: (kind: IdKind) => string,
  ) {}

  /** A technician sees only the orders assigned to them. */
  private visibleTo(user: CurrentUser): Order[] {
    return user.role === 'manager'
      ? this.data.orders
      : this.data.orders.filter((order) => order.technicianId === user.id);
  }

  search(query: OrderQuery, user: CurrentUser): Order[] {
    const today = dayOf(this.now());
    const text = trimToNull(query.search)?.toLowerCase();

    return this.visibleTo(user).filter(
      (order) =>
        (query.status.length === 0 || query.status.includes(order.status)) &&
        (!query.priority || order.priority === query.priority) &&
        (!query.technicianId || order.technicianId === query.technicianId) &&
        (!query.customerId || order.customerId === query.customerId) &&
        (!query.overdue || isOverdue(order, today)) &&
        isWithin(order.createdAt, query.createdFrom, query.createdTo) &&
        isWithin(order.completedAt, query.completedFrom, query.completedTo) &&
        isDueWithin(order.dueDate, query.dueFrom, query.dueTo) &&
        (!text ||
          order.title.toLowerCase().includes(text) ||
          numberOf(order).toLowerCase().includes(text) ||
          this.customer(order.customerId).name.toLowerCase().includes(text)),
    );
  }

  /** Orders without a due date come last in both directions. The number decides between equal ones. */
  sort(orders: Order[], sort: string | null, direction: string | null): Order[] {
    const turn = direction === 'asc' ? 1 : -1;
    const compare: Record<string, (a: Order, b: Order) => number> = {
      priority: (a, b) => turn * (PRIORITIES.indexOf(a.priority) - PRIORITIES.indexOf(b.priority)),
      createdAt: (a, b) => turn * (a.createdAt.getTime() - b.createdAt.getTime()),
      dueDate: (a, b) =>
        a.dueDate && b.dueDate
          ? turn * a.dueDate.localeCompare(b.dueDate)
          : Number(!a.dueDate) - Number(!b.dueDate),
    };
    const first = compare[sort ?? 'number'] ?? (() => 0);

    return orders.sort((a, b) => first(a, b) || turn * (a.number - b.number));
  }

  toListItem(order: Order): WorkOrderListItem {
    const today = dayOf(this.now());

    return {
      id: order.id,
      number: numberOf(order),
      title: order.title,
      customerId: order.customerId,
      customerName: this.customer(order.customerId).name,
      technicianId: order.technicianId,
      technicianName: this.nameOf(order.technicianId),
      priority: order.priority,
      status: order.status,
      dueDate: order.dueDate,
      isOverdue: isOverdue(order, today),
      isDueSoon: isDueSoon(order, today),
      createdAt: order.createdAt.toISOString(),
      completedAt: order.completedAt?.toISOString() ?? null,
    };
  }

  toResponse(order: Order, user: CurrentUser): WorkOrder {
    const customer = this.customer(order.customerId);

    return {
      id: order.id,
      number: numberOf(order),
      title: order.title,
      description: order.description,
      appliance: order.appliance,
      priority: order.priority,
      status: order.status,
      dueDate: order.dueDate,
      isOverdue: isOverdue(order, dayOf(this.now())),
      createdAt: order.createdAt.toISOString(),
      createdByName: this.nameOf(order.createdBy)!,
      completedAt: order.completedAt?.toISOString() ?? null,
      version: order.version,
      customer: { ...customer, email: user.role === 'manager' ? customer.email : null },
      technician: order.technicianId
        ? { id: order.technicianId, displayName: this.nameOf(order.technicianId)! }
        : null,
      lines: order.lines.map((line) => ({ ...line, total: totalOf([line]) })),
      labourTotal: totalOf(order.lines, 'labour'),
      partsTotal: totalOf(order.lines, 'part'),
      total: totalOf(order.lines),
      notes: order.notes.map((note) => ({
        id: note.id,
        text: note.text,
        authorName: this.nameOf(note.authorId)!,
        createdAt: note.createdAt.toISOString(),
      })),
      history: order.history.map((entry) => ({
        id: entry.id,
        action: entry.action,
        fromStatus: entry.fromStatus,
        toStatus: entry.toStatus,
        fromTechnicianName: this.nameOf(entry.fromTechnicianId),
        toTechnicianName: this.nameOf(entry.toTechnicianId),
        comment: entry.comment,
        changedByName: this.nameOf(entry.changedBy)!,
        changedAt: entry.changedAt.toISOString(),
      })),
      allowedActions: allowedActions(order, user),
    };
  }

  /** The order of someone else is "not found" for a technician, the same as an unknown id. */
  find(id: string, user: CurrentUser): Order {
    const order = this.visibleTo(user).find((one) => one.id === id.toLowerCase());
    if (!order) {
      throw notFound();
    }
    return order;
  }

  /** For a change. The version is the one the user saw. */
  findCurrent(id: string, version: number, user: CurrentUser): Order {
    const order = this.find(id, user);
    if (order.version !== version) {
      throw orderProblem('stale_version');
    }
    return order;
  }

  create(values: OrderValues, isArchived: boolean, user: CurrentUser): Order {
    if (isArchived) {
      throw orderProblem('customer_archived');
    }

    const number = Math.max(0, ...this.data.orders.map((order) => order.number)) + 1;
    const now = this.now();
    const order: Order = {
      id: idOf('order', number),
      number,
      ...detailsOf(values),
      customerId: values.customerId,
      status: 'new',
      technicianId: null,
      createdAt: now,
      createdBy: user.id,
      completedAt: null,
      version: 1,
      lines: [],
      notes: [],
      history: [
        {
          id: this.newId('history'),
          action: 'create',
          fromStatus: null,
          toStatus: 'new',
          fromTechnicianId: null,
          toTechnicianId: null,
          comment: null,
          changedBy: user.id,
          changedAt: now,
        },
      ],
    };
    this.data.orders.push(order);
    return order;
  }

  /** The customer comes first. When the order refuses it, the details are still untouched. */
  update(order: Order, values: OrderValues, isArchived: boolean, user: CurrentUser): void {
    const customer = permit('changeCustomer', order, user);
    if ('refusal' in customer && customer.refusal === 'role_not_allowed') {
      throw orderProblem(customer.refusal);
    }
    if (values.customerId !== order.customerId) {
      if ('refusal' in customer) {
        throw orderProblem('customer_locked');
      }
      if (isArchived) {
        throw orderProblem('customer_archived');
      }
      order.customerId = values.customerId;
      order.version++;
    }

    allow('edit', order, user);
    const details = detailsOf(values);
    const changed = (Object.keys(details) as (keyof typeof details)[]).some(
      (key) => details[key] !== order[key],
    );
    if (changed) {
      Object.assign(order, details);
      order.version++;
    }
  }

  assign(order: Order, technicianId: string, user: CurrentUser): void {
    const action = order.technicianId ? 'reassign' : 'assign';
    const { to } = allow(action, order, user);
    if (technicianId === order.technicianId) {
      return;
    }

    const technician = this.data.users.find((one) => one.id === technicianId);
    if (technician?.role !== 'technician' || !technician.isActive) {
      throw orderProblem('technician_not_available');
    }
    this.apply(order, action, user, null, { status: to, technicianId });
  }

  unassign(order: Order, user: CurrentUser): void {
    const { to } = allow('unassign', order, user);
    this.apply(order, 'unassign', user, null, { status: to, technicianId: null });
  }

  changeStatus(
    order: Order,
    action: StatusAction,
    comment: string | null,
    user: CurrentUser,
  ): void {
    const { to, commentRequired } = allow(action, order, user);
    if (commentRequired && !comment) {
      throw orderProblem('comment_required');
    }
    if (action === 'complete' && !hasLabour(order.lines)) {
      throw orderProblem('labour_required');
    }

    this.apply(order, action, user, comment, { status: to });
    if (action === 'complete') {
      order.completedAt = this.now();
    } else if (action === 'reopen') {
      order.completedAt = null;
    }
  }

  /** A note doesn't raise the version, so it never collides with someone else's edit. */
  addNote(order: Order, text: string, user: CurrentUser): void {
    allow('addNote', order, user);
    order.notes.push({
      id: this.newId('note'),
      authorId: user.id,
      text: text.trim(),
      createdAt: this.now(),
    });
  }

  addLine(order: Order, kind: LineKind, values: LineValues, user: CurrentUser): void {
    allow('editLines', order, user);
    order.lines.push({ id: this.newId('line'), kind, ...lineOf(values) });
    order.version++;
  }

  updateLine(order: Order, lineId: string, values: LineValues, user: CurrentUser): void {
    const line = findLine(order, lineId);
    allow('editLines', order, user);
    Object.assign(line, lineOf(values));
    order.version++;
  }

  removeLine(order: Order, lineId: string, user: CurrentUser): void {
    const line = findLine(order, lineId);
    allow('editLines', order, user);
    const rest = order.lines.filter((one) => one !== line);
    if (order.status === 'completed' && line.kind === 'labour' && !hasLabour(rest)) {
      throw orderProblem('labour_required');
    }
    order.lines = rest;
    order.version++;
  }

  /** Changes the order and writes the history row, which holds only what changed. */
  private apply(
    order: Order,
    action: Action,
    user: CurrentUser,
    comment: string | null,
    change: Partial<Pick<Order, 'status' | 'technicianId'>>,
  ): void {
    const { status, technicianId } = order;
    Object.assign(order, change);
    const statusChanged = order.status !== status;
    const technicianChanged = order.technicianId !== technicianId;

    order.history.push({
      id: this.newId('history'),
      action,
      fromStatus: statusChanged ? status : null,
      toStatus: statusChanged ? order.status : null,
      fromTechnicianId: technicianChanged ? technicianId : null,
      toTechnicianId: technicianChanged ? order.technicianId : null,
      comment,
      changedBy: user.id,
      changedAt: this.now(),
    });
    order.version++;
  }

  private customer(id: string) {
    return this.data.customers.find((customer) => customer.id === id)!;
  }

  private nameOf(userId: string | null): string | null {
    return this.data.users.find((user) => user.id === userId)?.displayName ?? null;
  }
}

function allow(action: Action, order: Order, user: CurrentUser) {
  const permitted = permit(action, order, user);
  if ('refusal' in permitted) {
    throw orderProblem(permitted.refusal);
  }
  return permitted;
}

function numberOf(order: Order): string {
  return `WO-${String(order.number).padStart(6, '0')}`;
}

function isOverdue(order: Order, today: string): boolean {
  return isOpen(order.status) && order.dueDate !== null && order.dueDate < today;
}

/** Due today or tomorrow, and still open. */
function isDueSoon(order: Order, today: string): boolean {
  return (
    isOpen(order.status) &&
    order.dueDate !== null &&
    order.dueDate >= today &&
    order.dueDate <= addDays(today, 1)
  );
}

/** The two days belong to the range. They run from midnight to midnight at the company. */
function isWithin(moment: Date | null, from: string | null, to: string | null): boolean {
  return (
    (!from || (moment !== null && moment >= startOf(from))) &&
    (!to || (moment !== null && moment < startOf(addDays(to, 1))))
  );
}

/** A due date is a day without a time, so the days are compared as text. */
function isDueWithin(day: string | null, from: string | null, to: string | null): boolean {
  return (!from || (day !== null && day >= from)) && (!to || (day !== null && day <= to));
}

function hasLabour(lines: Line[]): boolean {
  return lines.some((line) => line.kind === 'labour');
}

function findLine(order: Order, lineId: string): Line {
  const line = order.lines.find((one) => one.id === lineId.toLowerCase());
  if (!line) {
    throw orderProblem('line_not_found');
  }
  return line;
}

function detailsOf(values: OrderValues) {
  return {
    title: values.title.trim(),
    description: trimToNull(values.description),
    appliance: values.appliance.trim(),
    priority: values.priority,
    dueDate: values.dueDate ?? null,
  };
}

function lineOf(values: LineValues): LineValues {
  return {
    description: values.description.trim(),
    quantity: values.quantity,
    unitPrice: values.unitPrice,
  };
}
