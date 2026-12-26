import { TestBed } from '@angular/core/testing';
import { WorkOrderHistory } from './work-order-history';
import { HistoryEntry, WorkOrderStatus } from './work-order.model';

function entry(
  action: string,
  fromStatus: WorkOrderStatus | null,
  toStatus: WorkOrderStatus,
  technicians: { from?: string; to?: string } = {},
): HistoryEntry {
  return {
    id: action,
    action,
    fromStatus,
    toStatus,
    fromTechnicianName: technicians.from ?? null,
    toTechnicianName: technicians.to ?? null,
    comment: null,
    changedByName: 'Mara Lind',
    changedAt: '2026-03-10T09:00:00Z',
  };
}

describe('WorkOrderHistory', () => {
  /** The text and the status label of each entry, as [text, label]. */
  async function lines(...entries: HistoryEntry[]): Promise<[string, string | null][]> {
    const fixture = TestBed.createComponent(WorkOrderHistory);
    fixture.componentRef.setInput('entries', entries);
    await fixture.whenStable();

    const items: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('li'));
    return items.map((item) => {
      const label = item.querySelector('app-status-label');
      const line = label?.parentElement ?? item.querySelector('p:not(.quiet)');
      const name = label?.textContent?.trim() ?? null;
      const text = (line?.textContent ?? '').replace(/\s+/g, ' ').trim();
      return [name ? text.slice(0, -name.length).trim() : text, name];
    });
  }

  it('shows the new status next to a text that does not name it', async () => {
    expect(
      await lines(
        entry('create', null, 'new'),
        entry('start', 'assigned', 'inProgress'),
        entry('resume', 'waitingForParts', 'inProgress'),
        entry('reopen', 'completed', 'inProgress'),
        entry('unassign', 'assigned', 'new', { from: 'Nora Falk' }),
      ),
    ).toEqual([
      ['Created', 'New'],
      ['Started', 'In progress'],
      ['Resumed', 'In progress'],
      ['Reopened', 'In progress'],
      ['Unassigned from Nora Falk', 'New'],
    ]);
  });

  it('has no status label that repeats the text', async () => {
    expect(
      await lines(
        entry('assign', 'new', 'assigned', { to: 'Nora Falk' }),
        entry('waitForParts', 'inProgress', 'waitingForParts'),
        entry('complete', 'inProgress', 'completed'),
        entry('close', 'completed', 'closed'),
        entry('cancel', 'new', 'cancelled'),
      ),
    ).toEqual([
      ['Assigned to Nora Falk', null],
      ['Set to waiting for parts', null],
      ['Completed', null],
      ['Closed', null],
      ['Cancelled', null],
    ]);
  });

  it('has no status label when the status stays the same', async () => {
    expect(
      await lines(
        entry('reassign', 'assigned', 'assigned', { from: 'Nora Falk', to: 'Timo Berg' }),
      ),
    ).toEqual([['Reassigned from Nora Falk to Timo Berg', null]]);
  });

  it('keeps the label when only the name of a technician repeats it', async () => {
    expect(await lines(entry('unassign', 'assigned', 'new', { from: 'Newton Repairs' }))).toEqual([
      ['Unassigned from Newton Repairs', 'New'],
    ]);
  });

  it('shows an action it does not know as it came, with the status', async () => {
    expect(await lines(entry('pause', 'inProgress', 'waitingForParts'))).toEqual([
      ['pause', 'Waiting for parts'],
    ]);
  });
});
