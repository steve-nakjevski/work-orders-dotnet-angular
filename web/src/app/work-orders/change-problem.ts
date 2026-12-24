import { Component, computed, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { OrderChanges, Outcome } from './order-changes';

/**
 * Says why a change did not go through, next to the place where the user started it.
 * After a change by someone else, or without an answer, only the user can say what comes next.
 * So those two offer Reload and nothing is sent again.
 */
@Component({
  selector: 'app-change-problem',
  imports: [MatButtonModule],
  template: `
    @if (text(); as text) {
      <div class="problem">
        <p role="alert">{{ text }}</p>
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
    return kind === 'stale' || kind === 'noAnswer';
  });

  protected async reload(): Promise<void> {
    await this.changes.reload();
    this.reloaded.emit();
  }
}
