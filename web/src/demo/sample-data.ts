import { CurrentUser } from '../app/core/user.model';
import { Customer } from '../app/customers/customer.model';
import {
  HistoryEntry,
  LineKind,
  Priority,
  WorkOrderStatus,
} from '../app/work-orders/work-order.model';
import { addDays, dayOf, daysBetween, moveByDays } from './company-time';
import file from './sample-data.json';

export interface User extends CurrentUser {
  email: string;
  isActive: boolean;
}

export interface Line {
  id: string;
  kind: LineKind;
  description: string;
  quantity: number;
  unitPrice: number;
}

export interface Note {
  id: string;
  authorId: string;
  text: string;
  createdAt: Date;
}

export interface HistoryRow extends Pick<
  HistoryEntry,
  'id' | 'action' | 'fromStatus' | 'toStatus' | 'comment'
> {
  fromTechnicianId: string | null;
  toTechnicianId: string | null;
  changedBy: string;
  changedAt: Date;
}

export interface Order {
  id: string;
  number: number;
  customerId: string;
  title: string;
  description: string | null;
  appliance: string;
  priority: Priority;
  status: WorkOrderStatus;
  technicianId: string | null;
  dueDate: string | null;
  createdAt: Date;
  createdBy: string;
  completedAt: Date | null;
  version: number;
  lines: Line[];
  notes: Note[];
  history: HistoryRow[];
}

export interface Data {
  users: User[];
  customers: Customer[];
  orders: Order[];
}

export type IdKind = 'user' | 'customer' | 'order' | 'line' | 'note' | 'history';
const kinds: readonly IdKind[] = ['user', 'customer', 'order', 'line', 'note', 'history'];

/** The same number gives the same id, so the address of an order still works after a reload. */
export function idOf(kind: IdKind, number: number): string {
  return `${String(kinds.indexOf(kind) + 1).padStart(8, '0')}-0000-4000-8000-${String(number).padStart(12, '0')}`;
}

/** The file as JSON has it. TypeScript reads the choices in it only as text. */
interface Row {
  number: number;
  customerId: number;
  title: string;
  description?: string;
  appliance: string;
  priority: string;
  status: string;
  technicianId?: number;
  dueDate?: string;
  createdAt: string;
  createdBy: number;
  completedAt?: string;
  version: number;
  lines: { kind: string; description: string; quantity: number; unitPrice: number }[];
  notes: { authorId: number; text: string; createdAt: string }[];
  history: {
    action: string;
    fromStatus?: string;
    toStatus?: string;
    fromTechnicianId?: number;
    toTechnicianId?: number;
    comment?: string;
    changedBy: number;
    changedAt: string;
  }[];
}

/**
 * The sample data of the seeder, with every date moved by the same number of days, so the day
 * of the file becomes today.
 */
export function sampleData(now: Date): Data {
  const days = daysBetween(file.today, dayOf(now));
  const moved = (moment: string) => moveByDays(new Date(moment), days);
  const user = (number?: number) => (number === undefined ? null : idOf('user', number));

  let lines = 0;
  let notes = 0;
  let entries = 0;

  return {
    users: file.users.map((one) => ({
      ...one,
      id: idOf('user', one.id),
      role: one.role as User['role'],
    })),
    customers: file.customers.map((one: (typeof file.customers)[number]) => ({
      id: idOf('customer', one.id),
      name: one.name,
      phone: one.phone,
      email: one.email ?? null,
      address: one.address ?? null,
      isArchived: one.isArchived,
    })),
    orders: (file.orders as Row[]).map((row) => ({
      id: idOf('order', row.number),
      number: row.number,
      customerId: idOf('customer', row.customerId),
      title: row.title,
      description: row.description ?? null,
      appliance: row.appliance,
      priority: row.priority as Priority,
      status: row.status as WorkOrderStatus,
      technicianId: user(row.technicianId),
      dueDate: row.dueDate ? addDays(row.dueDate, days) : null,
      createdAt: moved(row.createdAt),
      createdBy: idOf('user', row.createdBy),
      completedAt: row.completedAt ? moved(row.completedAt) : null,
      version: row.version,
      lines: row.lines.map((line) => ({
        ...line,
        id: idOf('line', ++lines),
        kind: line.kind as LineKind,
      })),
      notes: row.notes.map((note) => ({
        id: idOf('note', ++notes),
        authorId: idOf('user', note.authorId),
        text: note.text,
        createdAt: moved(note.createdAt),
      })),
      history: row.history.map((entry) => ({
        id: idOf('history', ++entries),
        action: entry.action,
        fromStatus: (entry.fromStatus as WorkOrderStatus) ?? null,
        toStatus: (entry.toStatus as WorkOrderStatus) ?? null,
        fromTechnicianId: user(entry.fromTechnicianId),
        toTechnicianId: user(entry.toTechnicianId),
        comment: entry.comment ?? null,
        changedBy: idOf('user', entry.changedBy),
        changedAt: moved(entry.changedAt),
      })),
    })),
  };
}
