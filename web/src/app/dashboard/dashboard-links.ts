import { defaults, ListFilters, toParams } from '../work-orders/list-filters';
import { WorkOrderStatus } from '../work-orders/work-order.model';
import { DashboardNumbers } from './dashboard.model';

/**
 * The address of the list behind each number. The server counts with the same filters, so the list
 * has as many orders as the number says. The open statuses and the days come from its answer.
 */
export type ListAddress = Record<string, string | string[]>;

const listWith = (filters: Partial<ListFilters>): ListAddress =>
  toParams({ ...defaults, ...filters });

const openStatuses = (numbers: DashboardNumbers) => numbers.open.map(({ status }) => status);

export const openOrders = (numbers: DashboardNumbers) =>
  listWith({ status: openStatuses(numbers) });

export const withStatus = (status: WorkOrderStatus) => listWith({ status: [status] });

/** A new order never has a technician, and every other open order has one. */
export const notAssigned = (numbers: DashboardNumbers) =>
  numbers.open.find(({ status }) => status === 'new')?.count ?? 0;

export const overdueOrders = () => listWith({ overdue: true });

export const dueThisWeek = (numbers: DashboardNumbers) =>
  listWith({
    status: openStatuses(numbers),
    dueFrom: numbers.dueThisWeek.from,
    dueTo: numbers.dueThisWeek.to,
  });

export const dueToday = (numbers: DashboardNumbers) =>
  listWith({ status: openStatuses(numbers), dueFrom: numbers.today, dueTo: numbers.today });

/** Both days are included. */
export const completedBetween = (from: string, to: string) =>
  listWith({ completedFrom: from, completedTo: to });

export const openOf = (numbers: DashboardNumbers, technicianId: string) =>
  listWith({ status: openStatuses(numbers), technicianId });
