import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ChangeProblem } from './change-problem';
import { Outcome, problemOf } from './order-changes';

export interface CommentDialogData {
  /** The name of the action. It is the title and the button. */
  action: string;
  send: (comment: string) => Promise<Outcome>;
}

/**
 * Asks for the comment that an action needs. The dialog sends the action itself and stays open
 * until it worked, so the comment is still there after an error.
 */
@Component({
  selector: 'app-comment-dialog',
  imports: [
    ChangeProblem,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.action }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content>
        <mat-form-field>
          <mat-label>Comment</mat-label>
          <textarea matInput formControlName="comment" rows="4" maxlength="2000"></textarea>
          @if (error(); as error) {
            <mat-error>{{ error }}</mat-error>
          }
        </mat-form-field>
        <app-change-problem [outcome]="problem()" (reloaded)="ref.close()" />
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button matButton type="button" mat-dialog-close>Back</button>
        <button matButton="filled" type="submit" [disabled]="sending()">{{ data.action }}</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: 'mat-form-field { width: 100%; }',
})
export class CommentDialog {
  protected readonly data = inject<CommentDialogData>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<CommentDialog>);

  protected readonly form = new FormGroup({
    comment: new FormControl('', { nonNullable: true, validators: Validators.required }),
  });
  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected error(): string | null {
    const control = this.form.controls.comment;
    return control.hasError('required') ? 'Enter a comment.' : (control.getError('server') ?? null);
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      return;
    }

    this.sending.set(true);
    const outcome = await this.data.send(this.form.controls.comment.value.trim());
    this.sending.set(false);

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.ref.close();
    } else {
      this.problem.set(problemOf(outcome, this.form));
    }
  }
}
