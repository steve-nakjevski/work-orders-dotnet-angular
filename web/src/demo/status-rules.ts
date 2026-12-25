/**
 * A copy of the status rules in WorkOrder.cs, for the browser demo only. The demo has no server that could
 * send the allowed actions. This is the only allowed copy. The pages never use it, they read
 * allowedActions. The table in tests/allowed-actions.json is checked against both, so a change of only
 * one of them fails a test.
 */
import { Role } from '../app/core/user.model';
import { AllowedAction, WorkOrderStatus } from '../app/work-orders/work-order.model';

/** In the order in which the API lists them. */
export const ACTIONS = [
  'edit',
  'changeCustomer',
  'assign',
  'reassign',
  'unassign',
  'start',
  'waitForParts',
  'resume',
  'complete',
  'reopen',
  'close',
  'cancel',
  'addNote',
  'editLines',
] as const;
export type Action = (typeof ACTIONS)[number];

export type Refusal = 'role_not_allowed' | 'action_not_allowed';

interface Rule {
  from: readonly WorkOrderStatus[];
  /** Without this the status stays. */
  to?: WorkOrderStatus;
  managerOnly?: true;
  commentRequired?: true;
}

const OPEN: readonly WorkOrderStatus[] = ['new', 'assigned', 'inProgress', 'waitingForParts'];

const rules: Record<Action, Rule> = {
  edit: { from: [...OPEN, 'completed'], managerOnly: true },
  changeCustomer: { from: ['new'], managerOnly: true },
  assign: { from: ['new'], to: 'assigned', managerOnly: true },
  reassign: { from: ['assigned', 'inProgress', 'waitingForParts'], managerOnly: true },
  unassign: { from: ['assigned'], to: 'new', managerOnly: true },
  start: { from: ['assigned'], to: 'inProgress' },
  waitForParts: { from: ['inProgress'], to: 'waitingForParts', commentRequired: true },
  resume: { from: ['waitingForParts'], to: 'inProgress' },
  complete: { from: ['inProgress'], to: 'completed' },
  reopen: { from: ['completed'], to: 'inProgress', managerOnly: true, commentRequired: true },
  close: { from: ['completed'], to: 'closed', managerOnly: true },
  cancel: { from: OPEN, to: 'cancelled', managerOnly: true, commentRequired: true },
  addNote: { from: [...OPEN, 'completed'] },
  editLines: { from: ['inProgress', 'waitingForParts', 'completed'] },
};

export interface OrderState {
  status: WorkOrderStatus;
  technicianId: string | null;
}

export interface Actor {
  id: string;
  role: Role;
}

export function isOpen(status: WorkOrderStatus): boolean {
  return OPEN.includes(status);
}

/** The status after the action, or why it is refused. The role comes first, as in the API. */
export function permit(
  action: Action,
  order: OrderState,
  actor: Actor,
): { to: WorkOrderStatus; commentRequired: boolean } | { refusal: Refusal } {
  const rule = rules[action];
  const isManager = actor.role === 'manager';

  if (!isManager && rule.managerOnly) {
    return { refusal: 'role_not_allowed' };
  }
  if (!isManager && order.technicianId !== actor.id) {
    return { refusal: 'action_not_allowed' };
  }
  // Only a manager may correct the lines of a completed order.
  const lockedLines = action === 'editLines' && order.status === 'completed' && !isManager;
  if (!rule.from.includes(order.status) || lockedLines) {
    return { refusal: 'action_not_allowed' };
  }

  return { to: rule.to ?? order.status, commentRequired: rule.commentRequired ?? false };
}

export function allowedActions(order: OrderState, actor: Actor): AllowedAction[] {
  return ACTIONS.flatMap((action) => {
    const permitted = permit(action, order, actor);
    return 'refusal' in permitted ? [] : [{ action, commentRequired: permitted.commentRequired }];
  });
}
