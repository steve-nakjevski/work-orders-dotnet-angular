import { inject, Service, signal } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { firstValueFrom, Observable } from 'rxjs';
import { apiErrorOf } from '../core/api-error';
import { showFieldErrors } from '../core/server-errors';
import { WorkOrder } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

/**
 * How a change ended. Busy means that another change was under way and nothing was sent.
 * After noAnswer and serverError nobody knows if the change was saved.
 */
export type Outcome =
  | { kind: 'ok' }
  | { kind: 'busy' }
  | { kind: 'gone' }
  | { kind: 'stale' }
  | { kind: 'noAnswer' }
  | { kind: 'serverError' }
  | { kind: 'rule'; message: string }
  | { kind: 'invalid'; fieldErrors: Record<string, string[]> }
  | { kind: 'failed' };

export type LoadState = 'loading' | 'ready' | 'failed' | 'gone';

/**
 * The order of the details page, and the one way to change it. Every change goes through send.
 * So one change runs at a time, and the page always shows the order of the last answer.
 * Nothing is ever sent a second time from here. The user decides after a look at the order.
 */
@Service({ autoProvided: false })
export class OrderChanges {
  private readonly api = inject(WorkOrdersApi);
  private readonly current = signal<WorkOrder | null>(null);
  private readonly loadState = signal<LoadState>('loading');
  private readonly busy = signal(false);
  private id = '';

  readonly order = this.current.asReadonly();
  readonly state = this.loadState.asReadonly();
  readonly sending = this.busy.asReadonly();

  async load(id: string): Promise<void> {
    this.id = id;
    this.current.set(null);
    this.loadState.set('loading');

    try {
      const order = await firstValueFrom(this.api.get(id));
      // The user may have gone to another order while this one loaded.
      if (id === this.id) {
        this.current.set(order);
        this.loadState.set('ready');
      }
    } catch (error) {
      if (id === this.id) {
        this.loadState.set(apiErrorOf(error).status === 404 ? 'gone' : 'failed');
      }
    }
  }

  retry(): Promise<void> {
    return this.load(this.id);
  }

  /**
   * Gets the order again. The old one stays on the screen until the answer is there, and also
   * when none comes, so nothing the user typed is lost.
   */
  reload(): Promise<Outcome> {
    return this.send((order) => this.api.get(order.id));
  }

  async send(change: (order: WorkOrder) => Observable<WorkOrder>): Promise<Outcome> {
    const order = this.current();
    if (!order || this.busy()) {
      return { kind: 'busy' };
    }

    this.busy.set(true);
    try {
      this.current.set(await firstValueFrom(change(order)));
      return { kind: 'ok' };
    } catch (error) {
      return this.outcomeOf(error);
    } finally {
      this.busy.set(false);
    }
  }

  private outcomeOf(failure: unknown): Outcome {
    const error = apiErrorOf(failure);

    if (error.status === 0) {
      return { kind: 'noAnswer' };
    }
    if (error.status === 404) {
      // The order was deleted, or it now belongs to another technician.
      this.loadState.set('gone');
      return { kind: 'gone' };
    }
    if (error.code === 'work_order.stale_version') {
      return { kind: 'stale' };
    }
    if (error.status === 409 && error.message) {
      return { kind: 'rule', message: error.message };
    }
    if (error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
      return { kind: 'invalid', fieldErrors: error.fieldErrors };
    }
    if (error.status >= 500) {
      // The API saves first and then reads the order for the answer. That read can fail.
      return { kind: 'serverError' };
    }
    return { kind: 'failed' };
  }
}

/**
 * What is left to say after a change. Messages for a field go to the field of this form.
 * The answer is empty when there is nothing to say.
 */
export function problemOf(outcome: Outcome, form?: FormGroup): Outcome | null {
  if (outcome.kind === 'ok' || outcome.kind === 'busy' || outcome.kind === 'gone') {
    return null;
  }
  if (outcome.kind === 'invalid') {
    return form && showFieldErrors(form, outcome.fieldErrors) ? null : { kind: 'failed' };
  }
  return outcome;
}
