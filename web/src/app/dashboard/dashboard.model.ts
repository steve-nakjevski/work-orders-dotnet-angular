import { WorkOrderStatus } from '../work-orders/work-order.model';

/**
 * The numbers of the dashboard. A technician gets the numbers of their own orders.
 * The month is the company's month, and its two days are days like "2026-04-01".
 */
export interface DashboardNumbers {
  open: { status: WorkOrderStatus; count: number }[];
  overdue: number;
  completedThisMonth: number;
  monthStart: string;
  monthEnd: string;
}
