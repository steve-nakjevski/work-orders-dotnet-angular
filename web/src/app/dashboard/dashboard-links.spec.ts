import { numbers, TIMO_ROW } from '../testing/dashboard';
import {
  completedBetween,
  dueThisWeek,
  dueToday,
  notAssigned,
  openOf,
  openOrders,
  overdueOrders,
  withStatus,
} from './dashboard-links';

describe('the lists behind the numbers', () => {
  const open = ['new', 'assigned', 'inProgress', 'waitingForParts'];

  it('opens the statuses that the server counts as open', () => {
    expect(openOrders(numbers())).toEqual({ status: open });
    expect(openOrders(numbers({ open: [{ status: 'assigned', count: 1 }] }))).toEqual({
      status: ['assigned'],
    });
  });

  it('opens one status', () => {
    expect(withStatus('new')).toEqual({ status: ['new'] });
  });

  it('counts the new orders as the ones without a technician', () => {
    expect(notAssigned(numbers())).toBe(2);
    expect(notAssigned(numbers({ open: [] }))).toBe(0);
  });

  it('opens the overdue orders', () => {
    expect(overdueOrders()).toEqual({ overdue: 'true' });
  });

  it('opens the open orders due in the week that the server sent', () => {
    expect(dueThisWeek(numbers())).toEqual({
      status: open,
      dueFrom: '2026-04-13',
      dueTo: '2026-04-19',
    });
  });

  it('opens the open orders due on the day that is today for the server', () => {
    expect(dueToday(numbers())).toEqual({
      status: open,
      dueFrom: '2026-04-15',
      dueTo: '2026-04-15',
    });
  });

  it('opens the orders completed in a week or a month', () => {
    expect(completedBetween('2026-04-01', '2026-04-30')).toEqual({
      completedFrom: '2026-04-01',
      completedTo: '2026-04-30',
    });
  });

  it('opens the open orders of one technician', () => {
    expect(openOf(numbers(), TIMO_ROW.technicianId)).toEqual({
      status: open,
      technicianId: TIMO_ROW.technicianId,
    });
  });
});
