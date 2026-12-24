import { Component, computed, inject, input, linkedSignal, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Outcome } from '../core/outcome';
import { OrderChanges } from './order-changes';

/**
 * Says why a change did not go through, next to the place where the user started it.
 * After a change by someone else, and when nobody knows if the change was saved, only the user
 * can say what comes next. So those offer Reload and nothing is sent again.
 */
@Component({
  selector: 'app-change-problem',
  imports: [MatButtonModule],
  template: `
    @if (text(); as text) {
      <div class="problem">
        <p role="alert">{{ text }}</p>
        @if (reloadFailed()) {
          <p role="alert">The server still can't be reached. Try Reload again.</p>
        }
        @if (canReload()) {
          <button
            matButton="outlined"
            type="button"
            [disabled]="changes.sending()"
            (click)="reload()"
          >
            Reload
          </button>
        }
      </div>
    }
  `,
  styles: `
    .problem {
      margin-top: 12px;
      padding: 8px 12px;
      border-radius: 4px;
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
    }

    p {
      margin: 0;
    }

    p + p {
      margin-top: 4px;
    }

    button {
      margin-top: 8px;
    }
  `,
})
export class ChangeProblem {
  protected readonly changes = inject(OrderChanges);

  readonly outcome = input.required<Outcome | null>();
  readonly reloaded = output();

  protected readonly text = computed(() => {
    const outcome = this.outcome();
    switch (outcome?.kind) {
      case 'stale':
        return 'Someone else changed this order.';
      case 'noAnswer':
        return 'No answer from the server. Reload to see if it was saved.';
      case 'serverError':
        return 'The server reported an error. It may have been saved. Reload to see.';
      case 'rule':
        return outcome.message;
      case 'failed':
        return 'The change did not work. Try again.';
      default:
        return null;
    }
  });

  protected readonly canReload = computed(() => {
    const kind = this.outcome()?.kind;
    return kind === 'stale' || kind === 'noAnswer' || kind === 'serverError';
  });

  /** A new problem starts without it. */
  protected readonly reloadFailed = linkedSignal({
    source: this.outcome,
    computation: () => false,
  });

  /** The problem stays until the order is there again, or is gone. */
  protected async reload(): Promise<void> {
    const outcome = await this.changes.reload();
    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.reloaded.emit();
    } else if (outcome.kind !== 'busy') {
      this.reloadFailed.set(true);
    }
  }
}
