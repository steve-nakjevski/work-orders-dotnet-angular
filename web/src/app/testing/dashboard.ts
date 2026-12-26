import { DashboardNumbers } from '../dashboard/dashboard.model';
import { NORA, order, TIMO } from './work-order-list';

export const TIMO_ROW = { technicianId: TIMO, name: 'Timo Berg', count: 6 };
export const NORA_ROW = { technicianId: NORA, name: 'Nora Falk', count: 1 };

/** The answer of the dashboard to a manager. The day is Wednesday 15 April 2026. */
export const numbers = (changes: Partial<DashboardNumbers> = {}): DashboardNumbers => ({
  today: '2026-04-15',
  open: [
    { status: 'new', count: 2 },
    { status: 'assigned', count: 3 },
    { status: 'inProgress', count: 4 },
    { status: 'waitingForParts', count: 0 },
  ],
  overdue: 5,
  dueThisWeek: { from: '2026-04-13', to: '2026-04-19', count: 3, dueToday: 1 },
  doneOnTime: { onTime: 9, withDueDate: 11 },
  completedThisMonth: 17,
  monthStart: '2026-04-01',
  monthEnd: '2026-04-30',
  completedPerWeek: [
    { from: '2026-02-23', to: '2026-03-01', count: 4 },
    { from: '2026-03-02', to: '2026-03-08', count: 6 },
    { from: '2026-03-09', to: '2026-03-15', count: 0 },
    { from: '2026-03-16', to: '2026-03-22', count: 5 },
    { from: '2026-03-23', to: '2026-03-29', count: 8 },
    { from: '2026-03-30', to: '2026-04-05', count: 7 },
    { from: '2026-04-06', to: '2026-04-12', count: 9 },
    { from: '2026-04-13', to: '2026-04-19', count: 2 },
  ],
  openPerTechnician: [TIMO_ROW, NORA_ROW],
  needsAttention: [
    order({ dueDate: '2026-04-12', isOverdue: true }),
    order({ id: 'b', number: 'WO-000124', dueDate: '2026-04-16', isDueSoon: true }),
  ],
  ...changes,
});

/** The same for a technician, who has no new orders and no numbers of others. */
export const ownNumbers = (changes: Partial<DashboardNumbers> = {}): DashboardNumbers =>
  numbers({
    open: [
      { status: 'new', count: 0 },
      { status: 'assigned', count: 3 },
      { status: 'inProgress', count: 4 },
      { status: 'waitingForParts', count: 0 },
    ],
    openPerTechnician: null,
    ...changes,
  });
