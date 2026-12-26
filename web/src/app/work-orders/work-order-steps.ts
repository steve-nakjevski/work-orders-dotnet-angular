import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { Icon } from '../core/icon';
import { HistoryEntry, statusNames, WorkOrderStatus } from './work-order.model';

/** The way of an order from the first day to the last. Cancelled is not a step on it. */
const STEPS = ['new', 'assigned', 'inProgress', 'completed', 'closed'] as const;

export interface Step {
  name: string;
  state: 'done' | 'current' | 'open';
  /** When the order last moved into this step. A step that is still open has none. */
  date: string | null;
  /** The order is in this step and waits for parts. */
  waiting: boolean;
}

/** Waiting for parts is a part of the step In progress. */
const stepOf = (status: WorkOrderStatus | null) =>
  status === 'waitingForParts' ? 'inProgress' : status;

/**
 * The steps of an order for its page. This only reads what the server wrote down: the status
 * says where the order is, and the history says when it got there. A cancelled order has no steps.
 */
export function stepsOf(status: WorkOrderStatus, history: HistoryEntry[]): Step[] {
  const at = STEPS.findIndex((step) => step === stepOf(status));
  if (at < 0) {
    return [];
  }

  return STEPS.map((step, index) => ({
    name: statusNames[step],
    state: index < at || status === 'closed' ? 'done' : index === at ? 'current' : 'open',
    date: index <= at ? movedInto(step, history) : null,
    waiting: index === at && status === 'waitingForParts',
  }));
}

/** The last time, because a reopened order reaches a step twice. A resume moves into no step. */
function movedInto(step: WorkOrderStatus, history: HistoryEntry[]): string | null {
  const moves = history.filter(
    (entry) => stepOf(entry.toStatus) === step && stepOf(entry.fromStatus) !== step,
  );
  return moves.at(-1)?.changedAt ?? null;
}

/**
 * How far an order is. A wide page shows the five steps, a phone one line with a bar. The one
 * that is not shown is hidden with display: none, so a screen reader reads one of them.
 * A cancelled order shows the day and the reason in place of the steps.
 */
@Component({
  selector: 'app-work-order-steps',
  imports: [DatePipe, Icon],
  templateUrl: './work-order-steps.html',
  styleUrl: './work-order-steps.css',
})
export class WorkOrderSteps {
  readonly status = input.required<WorkOrderStatus>();
  readonly history = input.required<HistoryEntry[]>();

  protected readonly steps = computed(() => stepsOf(this.status(), this.history()));

  /** The current step, counted from one. A closed order stands on its last step. */
  protected readonly position = computed(() => {
    const current = this.steps().findIndex((step) => step.state === 'current');
    return current < 0 ? this.steps().length : current + 1;
  });

  protected readonly waiting = computed(() => this.status() === 'waitingForParts');

  /** The name of the current step for the short line: "In progress, waiting for parts". */
  protected readonly current = computed(() => {
    const name = this.steps()[this.position() - 1]?.name ?? '';
    return this.waiting() ? `${name}, waiting for parts` : name;
  });

  protected readonly cancellation = computed(
    () =>
      this.history()
        .filter((entry) => entry.toStatus === 'cancelled')
        .at(-1) ?? null,
  );
}
