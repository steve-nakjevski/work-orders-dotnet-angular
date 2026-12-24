import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Outcome } from './outcome';

/**
 * Says why a form was not saved, above its buttons.
 * A form that creates something names its list. Without an answer nobody knows if it was saved,
 * and a second send could create it twice. So the user gets a link to look first. The list opens
 * in a new tab, because the form and its text have to stay.
 */
@Component({
  selector: 'app-save-problem',
  imports: [RouterLink],
  template: `
    @if (text(); as text) {
      <div class="problem">
        <p role="alert">{{ text }}</p>
        @if (unsure() && list(); as list) {
          <a [routerLink]="list.link" target="_blank">Open the {{ list.name }} in a new tab</a>
        }
      </div>
    }
  `,
  styles: `
    .problem {
      margin-bottom: 12px;
      padding: 8px 12px;
      border-radius: 4px;
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
    }

    p {
      margin: 0;
    }

    a {
      display: inline-block;
      margin-top: 4px;
      color: inherit;
    }
  `,
})
export class SaveProblem {
  readonly outcome = input.required<Outcome | null>();
  /** The list to check, when a second send could create the same thing twice. */
  readonly list = input<{ link: string; name: string } | null>(null);

  protected readonly unsure = computed(() => {
    const kind = this.outcome()?.kind;
    return kind === 'noAnswer' || kind === 'serverError';
  });

  protected readonly text = computed(() => {
    const outcome = this.outcome();
    const next = this.list()
      ? 'It may have been saved. Check the list before you save again, or it could be created twice.'
      : 'Try again.';

    switch (outcome?.kind) {
      case 'noAnswer':
        return `No answer from the server. ${next}`;
      case 'serverError':
        return `The server reported an error. ${next}`;
      case 'rule':
        return outcome.message;
      case 'failed':
        return 'Saving did not work. Try again.';
      default:
        return null;
    }
  });
}
