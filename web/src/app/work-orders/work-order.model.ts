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

/** One row of the list. The server works out isOverdue with the company's date. */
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
  createdAt: string;
  completedAt: string | null;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface Technician {
  id: string;
  displayName: string;
}
