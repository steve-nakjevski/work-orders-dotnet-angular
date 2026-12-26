import { TestBed } from '@angular/core/testing';
import { stepsOf, WorkOrderSteps } from './work-order-steps';
import { HistoryEntry, WorkOrderStatus } from './work-order.model';

/** One entry of the history, on a day in March 2026. */
function entry(
  action: string,
  fromStatus: WorkOrderStatus | null,
  toStatus: WorkOrderStatus,
  day: number,
  comment: string | null = null,
): HistoryEntry {
  return {
    id: `${action}-${day}`,
    action,
    fromStatus,
    toStatus,
    fromTechnicianName: null,
    toTechnicianName: null,
    comment,
    changedByName: 'Mara Lind',
    changedAt: `2026-03-${day}T09:00:00Z`,
  };
}

const created = entry('create', null, 'new', 10);
const assigned = entry('assign', 'new', 'assigned', 11);
const started = entry('start', 'assigned', 'inProgress', 12);
const waiting = entry('waitForParts', 'inProgress', 'waitingForParts', 13);
const resumed = entry('resume', 'waitingForParts', 'inProgress', 14);
const completed = entry('complete', 'inProgress', 'completed', 15);
const reopened = entry('reopen', 'completed', 'inProgress', 16, 'The pump leaks again.');
const closed = entry('close', 'completed', 'closed', 17);

const at = (day: number) => `2026-03-${day}T09:00:00Z`;

describe('stepsOf', () => {
  const states = (status: WorkOrderStatus, history: HistoryEntry[]) =>
    stepsOf(status, history).map((step) => step.state);
  const dates = (status: WorkOrderStatus, history: HistoryEntry[]) =>
    stepsOf(status, history).map((step) => step.date);

  it('names the five steps of an order', () => {
    expect(stepsOf('new', [created]).map((step) => step.name)).toEqual([
      'New',
      'Assigned',
      'In progress',
      'Completed',
      'Closed',
    ]);
  });

  it('starts a new order at the first step, with the day it was created', () => {
    expect(states('new', [created])).toEqual(['current', 'open', 'open', 'open', 'open']);
    expect(dates('new', [created])).toEqual([at(10), null, null, null, null]);
  });

  it('checks the steps before the current one and gives each its day', () => {
    const history = [created, assigned, started];

    expect(states('assigned', [created, assigned])).toEqual([
      'done',
      'current',
      'open',
      'open',
      'open',
    ]);
    expect(states('inProgress', history)).toEqual(['done', 'done', 'current', 'open', 'open']);
    expect(dates('inProgress', history)).toEqual([at(10), at(11), at(12), null, null]);
    expect(states('completed', [...history, completed])).toEqual([
      'done',
      'done',
      'done',
      'current',
      'open',
    ]);
  });

  it('keeps an order that waits for parts on the step In progress', () => {
    const steps = stepsOf('waitingForParts', [created, assigned, started, waiting]);

    expect(steps.map((step) => step.state)).toEqual(['done', 'done', 'current', 'open', 'open']);
    expect(steps.map((step) => step.waiting)).toEqual([false, false, true, false, false]);
    expect(steps[2].date).toBe(at(12));
  });

  it('does not count a resume as a new start', () => {
    const steps = stepsOf('inProgress', [created, assigned, started, waiting, resumed]);

    expect(steps[2]).toMatchObject({ state: 'current', date: at(12), waiting: false });
  });

  it('opens the later steps again after a reopen', () => {
    const history = [created, assigned, started, completed, reopened];

    expect(states('inProgress', history)).toEqual(['done', 'done', 'current', 'open', 'open']);
    expect(dates('inProgress', history)).toEqual([at(10), at(11), at(16), null, null]);
  });

  it('takes the last day of a step that was reached twice', () => {
    const again = entry('complete', 'inProgress', 'completed', 18);
    const history = [created, assigned, started, completed, reopened, again];

    expect(dates('completed', history)).toEqual([at(10), at(11), at(16), at(18), null]);
  });

  it('goes back to the first step when the technician is taken off', () => {
    const unassigned = entry('unassign', 'assigned', 'new', 12);
    const history = [created, assigned, unassigned];

    expect(states('new', history)).toEqual(['current', 'open', 'open', 'open', 'open']);
    expect(dates('new', history)).toEqual([at(12), null, null, null, null]);
  });

  it('checks all five steps of a closed order', () => {
    const history = [created, assigned, started, completed, closed];

    expect(states('closed', history)).toEqual(['done', 'done', 'done', 'done', 'done']);
    expect(dates('closed', history)).toEqual([at(10), at(11), at(12), at(15), at(17)]);
  });

  it('has no steps for a cancelled order', () => {
    const cancelled = entry(
      'cancel',
      'assigned',
      'cancelled',
      12,
      'The customer bought a new one.',
    );

    expect(stepsOf('cancelled', [created, assigned, cancelled])).toEqual([]);
  });
});

describe('WorkOrderSteps', () => {
  async function show(status: WorkOrderStatus, history: HistoryEntry[]): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(WorkOrderSteps);
    fixture.componentRef.setInput('status', status);
    fixture.componentRef.setInput('history', history);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const text = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim();

  it('lists the steps in order and marks the current one', async () => {
    const root = await show('inProgress', [created, assigned, started]);
    const steps = Array.from(root.querySelectorAll('ol li'));

    expect(steps.map((step) => step.querySelector('.name')?.textContent)).toEqual([
      'New',
      'Assigned',
      'In progress',
      'Completed',
      'Closed',
    ]);
    expect(steps.map((step) => step.getAttribute('aria-current'))).toEqual([
      null,
      null,
      'step',
      null,
      null,
    ]);
  });

  it('gives a finished step a check and its date, and says that it is done', async () => {
    const root = await show('inProgress', [created, assigned, started]);
    const [first, , third, fourth] = Array.from(root.querySelectorAll('ol li'));

    expect(first.querySelector('.marker app-icon')?.getAttribute('data-icon')).toBe('check');
    expect(first.querySelector('.marker')?.getAttribute('aria-hidden')).toBe('true');
    expect(text(first.querySelector('.visually-hidden'))).toBe(', done');
    expect(text(first.querySelector('.date'))).toBe('Mar 10, 2026');
    expect(text(third.querySelector('.marker'))).toBe('3');
    expect(third.querySelector('.visually-hidden')).toBeNull();
    expect(text(third.querySelector('.date'))).toBe('Mar 12, 2026');
    expect(text(fourth.querySelector('.marker'))).toBe('4');
    expect(fourth.querySelector('.date')).toBeNull();
  });

  it('shows waiting for parts on the step In progress, with its name', async () => {
    const root = await show('waitingForParts', [created, assigned, started, waiting]);
    const third = root.querySelectorAll('ol li')[2];

    expect(third.getAttribute('aria-current')).toBe('step');
    expect(third.classList).toContain('waiting');
    expect(third.querySelector('.marker app-icon')?.getAttribute('data-icon')).toBe(
      'hourglass_empty',
    );
    expect(text(third.querySelector('.note'))).toBe('Waiting for parts');
    expect(third.querySelector('.date')).toBeNull();
  });

  it('has one short line for a phone', async () => {
    const working = await show('inProgress', [created, assigned, started]);
    const parts = await show('waitingForParts', [created, assigned, started, waiting]);
    const done = await show('closed', [created, assigned, started, completed, closed]);

    expect(text(working.querySelector('.short p'))).toBe('Step 3 of 5: In progress');
    expect(text(parts.querySelector('.short p'))).toBe(
      'Step 3 of 5: In progress, waiting for parts',
    );
    expect(parts.querySelector('.short')?.classList).toContain('waiting');
    expect(text(done.querySelector('.short p'))).toBe('Step 5 of 5: Closed');
  });

  it('fills the bar as far as the current step, hidden from a screen reader', async () => {
    const root = await show('inProgress', [created, assigned, started]);
    const bar = root.querySelector<HTMLElement>('.bar');

    expect(bar?.getAttribute('aria-hidden')).toBe('true');
    expect(bar?.querySelector<HTMLElement>('i')?.style.width).toBe('60%');
  });

  it('shows no steps for a cancelled order, but the day and the comment', async () => {
    const cancelled = entry(
      'cancel',
      'assigned',
      'cancelled',
      12,
      'The customer bought a new one.',
    );
    const root = await show('cancelled', [created, assigned, cancelled]);

    expect(root.querySelector('ol')).toBeNull();
    expect(root.querySelector('.short')).toBeNull();
    expect(text(root.querySelector('.cancelled'))).toBe(
      'Cancelled on Mar 12, 2026 The customer bought a new one.',
    );
  });
});
