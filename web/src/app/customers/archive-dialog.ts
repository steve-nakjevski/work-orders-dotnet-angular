import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { Outcome, problemOf } from '../core/outcome';
import { SaveProblem } from '../core/save-problem';

export interface ArchiveDialogData {
  name: string;
  send: () => Promise<Outcome>;
}

/**
 * Asks before a customer is archived. It sends the change itself and stays open until it worked.
 * It closes with true when the customer is archived or gone.
 */
@Component({
  selector: 'app-archive-dialog',
  imports: [MatButtonModule, MatDialogModule, SaveProblem],
  template: `
    <h2 mat-dialog-title>Archive {{ data.name }}?</h2>
    <mat-dialog-content>
      <p>An archived customer can't get new orders. Its orders stay. This can't be undone.</p>
      <app-save-problem [outcome]="problem()" />
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button matButton type="button" mat-dialog-close>Back</button>
      <button matButton="filled" type="button" [disabled]="sending()" (click)="archive()">
        Archive
      </button>
    </mat-dialog-actions>
  `,
})
export class ArchiveDialog {
  protected readonly data = inject<ArchiveDialogData>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ArchiveDialog, boolean>);

  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected async archive(): Promise<void> {
    if (this.sending()) {
      return;
    }

    this.sending.set(true);
    this.problem.set(null);
    const outcome = await this.data.send();
    this.sending.set(false);

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.ref.close(true);
    } else {
      this.problem.set(problemOf(outcome));
    }
  }
}
