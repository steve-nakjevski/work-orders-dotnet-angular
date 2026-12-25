import { WorkOrderListItem, WorkOrderStatus } from '../work-orders/work-order.model';

/**
 * The numbers of the dashboard. A technician gets the numbers of their own orders.
 * The days are days at the company, like "2026-04-01". The server works out today, the week and the month.
 */
export interface DashboardNumbers {
  today: string;
  /** The four open statuses in their order, also with 0. */
  open: { status: WorkOrderStatus; count: number }[];
  overdue: number;
  /** The open orders due from Monday to Sunday of this week. */
  dueThisWeek: { from: string; to: string; count: number; dueToday: number };
  /** Of the orders completed this month that have a due date, how many were completed by that date. */
  doneOnTime: { onTime: number; withDueDate: number };
  completedThisMonth: number;
  monthStart: string;
  monthEnd: string;
  /** Eight weeks from Monday to Sunday, the oldest first and the current week last. */
  completedPerWeek: { from: string; to: string; count: number }[];
  /** The highest count first. A technician gets null. */
  openPerTechnician: { technicianId: string; name: string; count: number }[] | null;
  /** Up to five open orders with a due date, the earliest first. */
  needsAttention: WorkOrderListItem[];
}
