import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { ChangeProblem } from './change-problem';
import { Outcome, problemOf } from './order-changes';

export interface ConfirmDialogData {
  /** One sentence on what will happen. */
  text: string;
  /** The name of the button that does it. */
  confirm: string;
  send: () => Promise<Outcome>;
}

/** Asks before a change that can't be undone. It sends the change itself and closes after it. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [ChangeProblem, MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>Are you sure?</h2>
    <mat-dialog-content>
      <p>{{ data.text }}</p>
      <app-change-problem [outcome]="problem()" (reloaded)="ref.close()" />
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button matButton type="button" mat-dialog-close>Back</button>
      <button matButton="filled" type="button" [disabled]="sending()" (click)="confirm()">
        {{ data.confirm }}
      </button>
    </mat-dialog-actions>
  `,
})
export class ConfirmDialog {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<ConfirmDialog>);

  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected async confirm(): Promise<void> {
    this.sending.set(true);
    const outcome = await this.data.send();
    this.sending.set(false);

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.ref.close();
    } else {
      this.problem.set(problemOf(outcome));
    }
  }
}
