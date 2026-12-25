import { Paged } from '../core/paged.model';

export const STATUSES = [
  'new',
  'assigned',
  'inProgress',
  'waitingForParts',
  'completed',
  'closed',
  'cancelled',
] as const;
export type WorkOrderStatus = (typeof STATUSES)[number];

export const PRIORITIES = ['low', 'normal', 'high', 'urgent'] as const;
export type Priority = (typeof PRIORITIES)[number];

export const statusNames: Record<WorkOrderStatus, string> = {
  new: 'New',
  assigned: 'Assigned',
  inProgress: 'In progress',
  waitingForParts: 'Waiting for parts',
  completed: 'Completed',
  closed: 'Closed',
  cancelled: 'Cancelled',
};

export const priorityNames: Record<Priority, string> = {
  low: 'Low',
  normal: 'Normal',
  high: 'High',
  urgent: 'Urgent',
};

/**
 * One row of the list. The server works out isOverdue and isDueSoon with the company's date:
 * an open order is due soon when its due date is today or tomorrow.
 */
export interface WorkOrderListItem {
  id: string;
  number: string;
  title: string;
  customerId: string;
  customerName: string;
  technicianId: string | null;
  technicianName: string | null;
  priority: Priority;
  status: WorkOrderStatus;
  dueDate: string | null;
  isOverdue: boolean;
  isDueSoon: boolean;
  createdAt: string;
  completedAt: string | null;
}

/** One page of the list, with the day at the company. The page never asks the browser for the day. */
export interface WorkOrderListResult extends Paged<WorkOrderListItem> {
  today: string;
}

export interface Technician {
  id: string;
  displayName: string;
}

export type LineKind = 'labour' | 'part';

export const lineKindNames: Record<LineKind, string> = { labour: 'Labour', part: 'Part' };

export interface WorkOrderLine {
  id: string;
  kind: LineKind;
  description: string;
  quantity: number;
  unitPrice: number;
  total: number;
}

export interface WorkOrderNote {
  id: string;
  text: string;
  authorName: string;
  createdAt: string;
}

export interface HistoryEntry {
  id: string;
  action: string;
  fromStatus: WorkOrderStatus | null;
  toStatus: WorkOrderStatus | null;
  fromTechnicianName: string | null;
  toTechnicianName: string | null;
  comment: string | null;
  changedByName: string;
  changedAt: string;
}

/** The server may add actions. So the name is plain text here, and the page shows what it knows. */
export interface AllowedAction {
  action: string;
  commentRequired: boolean;
}

/** The actions that the status endpoint takes. */
export type StatusAction =
  'start' | 'waitForParts' | 'resume' | 'complete' | 'reopen' | 'close' | 'cancel';

/** The email is empty for a technician. */
export interface WorkOrderCustomer {
  id: string;
  name: string;
  phone: string;
  email: string | null;
  address: string | null;
  isArchived: boolean;
}

/** One order with everything the details page shows. Every change answers with this again. */
export interface WorkOrder {
  id: string;
  number: string;
  title: string;
  description: string | null;
  appliance: string;
  priority: Priority;
  status: WorkOrderStatus;
  dueDate: string | null;
  isOverdue: boolean;
  createdAt: string;
  createdByName: string;
  completedAt: string | null;
  version: number;
  customer: WorkOrderCustomer;
  technician: Technician | null;
  lines: WorkOrderLine[];
  labourTotal: number;
  partsTotal: number;
  total: number;
  notes: WorkOrderNote[];
  history: HistoryEntry[];
  allowedActions: AllowedAction[];
}

/** What the form of an order sends. */
export interface OrderValues {
  customerId: string;
  title: string;
  description: string | null;
  appliance: string;
  priority: Priority;
  dueDate: string | null;
}

/** What the user types for a line. The kind is set when the line is added and stays. */
export interface LineValues {
  description: string;
  quantity: number;
  unitPrice: number;
}
