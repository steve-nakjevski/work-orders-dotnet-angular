import table from '../../../tests/allowed-actions.json';
import { STATUSES, WorkOrderStatus } from '../app/work-orders/work-order.model';
import { Actor, allowedActions } from './status-rules';

const manager: Actor = { id: 'm', role: 'manager' };
const assigned: Actor = { id: 't', role: 'technician' };
const other: Actor = { id: 'o', role: 'technician' };

/** An order in this status. A New order has no technician, so nobody is the assigned one. */
const orderIn = (status: WorkOrderStatus) => ({
  status,
  technicianId: status === 'new' ? null : assigned.id,
});

const listed = (status: WorkOrderStatus, actor: Actor) => allowedActions(orderIn(status), actor);

const expected = (actions: string[]) =>
  actions.map((action) => ({ action, commentRequired: table.commentRequired.includes(action) }));

// The .NET tests check the real rules against the same table.
describe('the copy of the status rules', () => {
  it('has the same statuses as the table', () => {
    expect(Object.keys(table.allowed)).toEqual([...STATUSES]);
  });

  it.each(STATUSES)('follows the table for %s', (status) => {
    const row = table.allowed[status];

    expect(listed(status, manager)).toEqual(expected(row.manager));
    expect(listed(status, assigned)).toEqual(expected(row.assignedTechnician));
    expect(listed(status, other)).toEqual([]);
  });
});
