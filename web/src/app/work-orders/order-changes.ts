import { inject, linkedSignal, Service, signal, WritableSignal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { apiErrorOf } from '../core/api-error';
import { Outcome, outcomeOf } from '../core/outcome';
import { WorkOrder } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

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
   * A place for the reason why a change did not go through. The reason is about the order on
   * the page. So it is empty again when a change that worked, or a reload, brings a new order.
   * A change that failed brings none and leaves it.
   */
  problem(): WritableSignal<Outcome | null> {
    return linkedSignal({ source: this.current, computation: (): Outcome | null => null });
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
      const outcome = outcomeOf(error);
      if (outcome.kind === 'gone') {
        // The order was deleted, or it now belongs to another technician.
        this.loadState.set('gone');
      }
      return outcome;
    } finally {
      this.busy.set(false);
    }
  }
}
